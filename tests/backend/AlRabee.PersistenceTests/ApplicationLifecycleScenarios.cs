using System.Security.Cryptography;
using AlRabee.Application.Applications;
using AlRabee.Domain.Applications;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Applications;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class ApplicationLifecycleScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, AlRabee.Infrastructure.Candidates.CvStorage storage, Guid app, Guid owner, Guid session, Guid other, Guid otherSession, Guid employer, Guid employerSession, DateTimeOffset now)
    {
        await using var db = new AlRabeeDbContext(options);
        var staff = Guid.NewGuid();
        var staffSession = Guid.NewGuid();
        db.Users.Add(new UserRecord { Id = staff, NormalizedEmail = "LIFECYCLE-STAFF@EXAMPLE.INVALID", DisplayName = "Synthetic", EmailConfirmed = true, CreatedAt = now });
        db.StaffAccounts.Add(new StaffAccountRecord { UserId = staff, PasswordHash = "synthetic", ProtectedTotpSeed = "synthetic", Enabled = true });
        db.StaffSessions.Add(new StaffSessionRecord { Id = staffSession, UserId = staff, Digest = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), CreatedAt = now.AddMinutes(-1), ExpiresAt = now.AddHours(1) });
        await db.SaveChangesAsync();
        var clock = new FixedClock(now);
        async Task<LifecycleResult> Change(Guid actor, Guid auth, bool candidate, long revision, ApplicationCommand command, string? reason = null)
        {
            await using var context = new AlRabeeDbContext(options);
            return await new EfApplicationLifecycle(context, clock).ChangeAsync(actor, auth, app, revision, command, reason, candidate, default);
        }
        var service = new EfApplicationLifecycle(db, clock);
        Assert.Equal(LifecycleOutcome.Forbidden, (await Change(staff, staffSession, false, 0, ApplicationCommand.BeginReview, "private")).Outcome);
        Assert.Equal(LifecycleOutcome.Forbidden, (await Change(employer, employerSession, true, 0, ApplicationCommand.Withdraw)).Outcome);
        Assert.Equal(LifecycleOutcome.NotFound, (await Change(other, otherSession, true, 0, ApplicationCommand.Withdraw)).Outcome);
        Assert.Equal(LifecycleOutcome.NotFound, (await service.ReadAsync(other, otherSession, app, true, default)).Outcome);
        Assert.Null(await service.CandidateHistoryAsync(other, otherSession, app, default));
        db.StaffPermissions.Add(new StaffPermissionRecord { UserId = staff, Permission = (int)StaffPermission.ManageApplications });
        await db.SaveChangesAsync();
        Assert.Equal(LifecycleOutcome.Conflict, (await Change(staff, staffSession, false, 0, ApplicationCommand.Accept, "private")).Outcome);
        var auditCount = await db.AuditEvents.CountAsync(x => x.TargetId == app);
        await StaffRevocationRace.VerifyAsync(options, staff, now,
            (context, auth, ct) => new EfApplicationLifecycle(context, clock).ChangeAsync(staff, auth, app, 0, ApplicationCommand.BeginReview, "Synthetic", false, ct),
            result => Assert.Equal(LifecycleOutcome.Forbidden, result.Outcome));
        await StaffRevocationRace.VerifyAsync(options, staff, now,
            (context, auth, ct) => new EfApplicationLifecycle(context, clock).StaffHistoryAsync(staff, auth, app, ct), result => Assert.Null(result));
        Assert.Equal(auditCount, await db.AuditEvents.CountAsync(x => x.TargetId == app));
        var race = await Task.WhenAll(Change(staff, staffSession, false, 0, ApplicationCommand.BeginReview, "private reason"), Change(staff, staffSession, false, 0, ApplicationCommand.BeginReview, "private reason"));
        Assert.Single(race, x => x.Outcome == LifecycleOutcome.Saved);
        Assert.Single(race, x => x.Outcome == LifecycleOutcome.Conflict);
        var review = await service.ReadAsync(owner, session, app, true, default);
        Assert.Equal("Review", review.State!.Status);
        Assert.Equal(1L, review.State.Revision);
        await StaffCandidateScenarios.VerifyAsync(options, storage, app, staff, staffSession, owner, session, employer, employerSession, now);
        await DashboardScenarios.VerifyAsync(options, app, owner, session, employer, employerSession, staff, staffSession, now);
        var internalHistory = (await service.StaffHistoryAsync(staff, staffSession, app, default))!;
        Assert.Equal("private reason", internalHistory[0].Reason);
        Assert.Equal(staff, internalHistory[0].ActorUserId);
        var publicHistory = (await service.CandidateHistoryAsync(owner, session, app, default))!;
        Assert.Equal(2, publicHistory.Count);
        Assert.DoesNotContain("private reason", System.Text.Json.JsonSerializer.Serialize(publicHistory));
        Assert.DoesNotContain(staff.ToString(), System.Text.Json.JsonSerializer.Serialize(publicHistory));
        Assert.Equal(LifecycleOutcome.Saved, (await Change(staff, staffSession, false, 1, ApplicationCommand.MarkInterview, "invite")).Outcome);
        var pendingInterview = await CoordinationScenarios.VerifyAsync(options, app, staff, staffSession, owner, session, other, otherSession, employer, employerSession, now);
        // Mutually exclusive terminal decisions: exactly one succeeds at the same revision.
        var terminal = await Task.WhenAll(Change(staff, staffSession, false, 2, ApplicationCommand.Accept, "accept"), Change(owner, session, true, 2, ApplicationCommand.Withdraw));
        Assert.Single(terminal, x => x.Outcome == LifecycleOutcome.Saved);
        Assert.Single(terminal, x => x.Outcome == LifecycleOutcome.Conflict);
        Assert.Equal(LifecycleOutcome.Conflict, (await Change(owner, session, true, 3, ApplicationCommand.Withdraw)).Outcome);
        Assert.Equal("Cancelled", await db.Set<AlRabee.Infrastructure.Persistence.Records.Coordination.InterviewRecord>().Where(i => i.Id == pendingInterview).Select(i => i.Status).SingleAsync());
        // Isolated synthetic test cleanup: following BE-13 tests assert the outbox-only inbox.
        await db.Notifications.Where(n => (n.UserId == owner && n.Type.StartsWith("Interview.")) || (n.UserId == employer && n.Type == "Staffing.Message")).ExecuteDeleteAsync();
        Assert.Equal(4, await db.StatusHistory.CountAsync(x => x.ApplicationId == app));
        Assert.Equal(4, await db.AuditEvents.CountAsync(x => x.TargetId == app && (x.Action == "Application.Submitted" || x.Action == "Application.BeginReview" || x.Action == "Application.MarkInterview" || x.Action == "Application.Accept" || x.Action == "Application.Withdraw")));
        await db.StaffPermissions.Where(x => x.UserId == staff).ExecuteDeleteAsync();
        Assert.Equal(LifecycleOutcome.Forbidden, (await service.ReadAsync(staff, staffSession, app, false, default)).Outcome);
        Assert.Null(await service.StaffHistoryAsync(staff, staffSession, app, default));
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    { public override DateTimeOffset GetUtcNow() => now; }
}
