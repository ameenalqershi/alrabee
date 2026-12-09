using System.Security.Cryptography;
using AlRabee.Application.Moderation;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Moderation;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Moderation;
using Microsoft.EntityFrameworkCore;
namespace AlRabee.PersistenceTests;

internal static class ModerationScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Guid[] jobs, Guid hidden, Guid owner, Guid session, Guid other, Guid otherSession, Guid employer, Guid employerSession, DateTimeOffset now)
    {
        await using var db = new AlRabeeDbContext(options);
        var staff = Guid.NewGuid(); var staffSession = Guid.NewGuid();
        string Digest() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        db.Users.Add(new UserRecord { Id = staff, NormalizedEmail = "MODERATION-STAFF@EXAMPLE.INVALID", DisplayName = "Synthetic", EmailConfirmed = true, CreatedAt = now });
        db.StaffAccounts.Add(new StaffAccountRecord { UserId = staff, Enabled = true, PasswordHash = "synthetic", ProtectedTotpSeed = "synthetic" });
        db.StaffSessions.Add(new StaffSessionRecord { Id = staffSession, UserId = staff, Digest = Digest(), CreatedAt = now.AddMinutes(-1), ExpiresAt = now.AddHours(1) });
        var refresh = Digest();
        db.RefreshGrants.Add(new RefreshGrantRecord { Digest = refresh, SessionId = otherSession, IssuedAt = now.AddMinutes(-1) });
        await db.SaveChangesAsync();
        var clock = new FixedClock(now);
        async Task<T> Run<T>(Func<EfPlatformModeration, Task<T>> action)
        { await using var ctx = new AlRabeeDbContext(options); return await action(new EfPlatformModeration(ctx, clock)); }
        var id = Guid.NewGuid();
        Task<ReportResult> Submit() => Run(s => s.SubmitAsync(owner, session, jobs[0], id, "Fraud", "Synthetic report", default));
        Assert.Equal(ModerationOutcome.NotFound, (await Run(s => s.SubmitAsync(owner, session, hidden, Guid.NewGuid(), "Fraud", "Synthetic", default))).Outcome);
        Assert.Equal(ModerationOutcome.Forbidden, (await Run(s => s.SubmitAsync(owner, otherSession, jobs[0], id, "Fraud", "Synthetic", default))).Outcome);
        var race = await Task.WhenAll(Submit(), Submit());
        Assert.Single(race, r => r.Outcome == ModerationOutcome.Saved);
        Assert.Single(race, r => r.Outcome == ModerationOutcome.Replayed);
        Assert.Equal(ModerationOutcome.Conflict, (await Run(s => s.SubmitAsync(owner, session, jobs[0], Guid.NewGuid(), "Fraud", "duplicate", default))).Outcome);
        Assert.Null(await Run(s => s.ReadOwnAsync(other, otherSession, id, default)));
        Assert.Null(await Run(s => s.ReadOwnAsync(employer, employerSession, id, default)));
        Assert.Null(await Run(s => s.ListReportsAsync(staff, staffSession, null, null, 20, default)));
        Assert.Null(await Run(s => s.ListReportsAsync(employer, employerSession, null, null, 20, default)));
        db.StaffPermissions.Add(new StaffPermissionRecord { UserId = staff, Permission = (int)StaffPermission.ReviewReports });
        await db.SaveChangesAsync();
        Assert.Equal(id, Assert.Single((await Run(s => s.ListReportsAsync(staff, staffSession, "Submitted", null, 20, default)))!.Items).Id);
        Assert.Equal(ModerationOutcome.Forbidden, (await Run(s => s.ChangeAccountAsync(staff, staffSession, other, 0, true, "reason", default))).Outcome);
        Assert.Equal(ModerationOutcome.Conflict, (await Run(s => s.DecideAsync(staff, staffSession, id, 0, "Resolve", "reason", default))).Outcome);
        Task<ReportResult> Review() => Run(s => s.DecideAsync(staff, staffSession, id, 0, "BeginReview", "internal reason", default));
        var decisions = await Task.WhenAll(Review(), Review());
        Assert.Single(decisions, r => r.Outcome == ModerationOutcome.Saved); Assert.Single(decisions, r => r.Outcome == ModerationOutcome.Conflict);
        Assert.Equal(ModerationOutcome.Saved, (await Run(s => s.DecideAsync(staff, staffSession, id, 1, "Resolve", "private resolution", default))).Outcome);
        Assert.Equal(ModerationOutcome.Conflict, (await Run(s => s.DecideAsync(staff, staffSession, id, 2, "Dismiss", "reason", default))).Outcome);
        var history = (await Run(s => s.ReportHistoryAsync(staff, staffSession, id, default)))!;
        Assert.Equal(2, history.Count); Assert.Equal(staff, history[0].ActorId);
        Assert.DoesNotContain("private resolution", System.Text.Json.JsonSerializer.Serialize(await Run(s => s.ReadOwnAsync(owner, session, id, default))));
        // Close nine subsequent reports; the eleventh within one day is rejected.
        for (var i = 1; i < 10; i++)
        {
            var next = Guid.NewGuid();
            Assert.Equal(ModerationOutcome.Saved, (await Run(s => s.SubmitAsync(owner, session, jobs[0], next, "Other", "Synthetic", default))).Outcome);
            Assert.Equal(ModerationOutcome.Saved, (await Run(s => s.DecideAsync(staff, staffSession, next, 0, "BeginReview", "reason", default))).Outcome);
            Assert.Equal(ModerationOutcome.Saved, (await Run(s => s.DecideAsync(staff, staffSession, next, 1, "Dismiss", "reason", default))).Outcome);
        }
        Assert.Equal(ModerationOutcome.Quota, (await Run(s => s.SubmitAsync(owner, session, jobs[1], Guid.NewGuid(), "Fraud", "Synthetic", default))).Outcome);
        db.StaffPermissions.Add(new StaffPermissionRecord { UserId = staff, Permission = (int)StaffPermission.ManageUsers });
        await db.SaveChangesAsync();
        Assert.Equal(ModerationOutcome.Invalid, (await Run(s => s.ChangeAccountAsync(staff, staffSession, staff, 0, true, "reason", default))).Outcome);
        var access = await db.PublicSessions.Where(s => s.Id == otherSession).Select(s => s.AccessDigest).SingleAsync();
        var credential = await db.Users.Where(u => u.Id == other).Select(u => u.PasswordHash).SingleAsync();
        var store = new EfPublicSessionStore(db);
        Assert.NotNull(await store.AuthenticateAsync(access, now, default));
        Assert.Equal(ModerationOutcome.Saved, (await Run(s => s.ChangeAccountAsync(staff, staffSession, other, 0, true, "verified abuse", default))).Outcome);
        Assert.True((await Run(s => s.ReadAccountAsync(staff, staffSession, other, default)))!.Suspended);
        Assert.Null(await store.AuthenticateAsync(access, now, default));
        Assert.Null(await store.RotateAsync(refresh, Digest(), Digest(), now, default));
        Assert.Null(await store.CreateAsync(other, credential!, null, Digest(), Digest(), now, default));
        Assert.Equal(ModerationOutcome.Forbidden, (await Run(s => s.SubmitAsync(other, otherSession, jobs[1], Guid.NewGuid(), "Other", "Synthetic", default))).Outcome);
        Assert.Equal(ModerationOutcome.Conflict, (await Run(s => s.ChangeAccountAsync(staff, staffSession, other, 0, false, "stale", default))).Outcome);
        Assert.Equal(ModerationOutcome.Saved, (await Run(s => s.ChangeAccountAsync(staff, staffSession, other, 1, false, "appeal approved", default))).Outcome);
        Assert.Null(await store.AuthenticateAsync(access, now, default));
        Assert.NotNull(await store.CreateAsync(other, credential!, null, Digest(), Digest(), now, default));
        Assert.Equal(2, await db.Set<ModerationDecisionRecord>().CountAsync(r => r.AccountUserId == other));
        Assert.Equal(2, await db.AuditEvents.CountAsync(a => a.TargetId == other && (a.Action == "Account.Suspend" || a.Action == "Account.Reinstate")));
        await db.StaffPermissions.Where(p => p.UserId == staff).ExecuteDeleteAsync();
        Assert.Null(await Run(s => s.ReportHistoryAsync(staff, staffSession, id, default)));
        Assert.Null(await Run(s => s.ReadAccountAsync(staff, staffSession, other, default)));
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
}
