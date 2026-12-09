using AlRabee.Application.Coordination;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Coordination;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Coordination;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using Microsoft.EntityFrameworkCore;
namespace AlRabee.PersistenceTests;

internal static class CoordinationScenarios
{
    public static async Task<Guid> VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Guid app, Guid staff, Guid staffSession, Guid owner, Guid session, Guid other, Guid otherSession, Guid employer, Guid employerSession, DateTimeOffset now)
    {
        await using var db = new AlRabeeDbContext(options);
        var clock = new MutableClock(now);
        async Task<T> Run<T>(Func<EfCoordination, Task<T>> action)
        { await using var c = new AlRabeeDbContext(options); return await action(new(c, clock)); }
        var org = await db.Applications.Where(a => a.Id == app).Select(a => a.OrganizationId).SingleAsync();
        var request = Guid.NewGuid(); var otherOrg = Guid.NewGuid(); var foreign = Guid.NewGuid();
        db.Organizations.Add(new OrganizationRecord { Id = otherOrg, Name = "Synthetic foreign", Status = "Verified", CreatedAt = now });
        db.Memberships.Add(new MembershipRecord { UserId = employer, OrganizationId = org, Role = "Owner", CreatedAt = now });
        db.StaffingRequests.AddRange(new[] { (request, org), (foreign, otherOrg) }.Select(p => new StaffingRequestRecord { Id = p.Item1, OrganizationId = p.Item2, SubmittedByUserId = employer, Title = "Synthetic", Headcount = 1, City = "عدن", EmploymentType = "FullTime", Requirements = "Synthetic", Status = "Submitted", CreatedAt = now, UpdatedAt = now }));
        await db.SaveChangesAsync();
        var message = Guid.NewGuid();
        Assert.Equal(CoordinationOutcome.Forbidden, (await Run(s => s.SendAsync(owner, session, request, false, message, "text", default))).Outcome);
        Assert.Equal(CoordinationOutcome.NotFound, (await Run(s => s.SendAsync(employer, employerSession, foreign, false, message, "text", default))).Outcome);
        Task<CoordinationResult<StaffingMessage>> Send() => Run(s => s.SendAsync(employer, employerSession, request, false, message, "need details", default));
        var race = await Task.WhenAll(Send(), Send());
        Assert.Single(race, r => r.Outcome == CoordinationOutcome.Saved); Assert.Single(race, r => r.Outcome == CoordinationOutcome.Replayed);
        Assert.Equal(CoordinationOutcome.Conflict, (await Run(s => s.SendAsync(employer, employerSession, request, false, message, "changed", default))).Outcome);
        // Dashboard fixture may already have granted ReviewStaffing.
        if (!await db.StaffPermissions.AnyAsync(p => p.UserId == staff && p.Permission == (int)StaffPermission.ReviewStaffing))
        { db.StaffPermissions.Add(new() { UserId = staff, Permission = (int)StaffPermission.ReviewStaffing }); await db.SaveChangesAsync(); }
        var reply = Guid.NewGuid();
        // Fail the actual notification insert and prove message + audit roll back together.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION recruitment.test_coordination_notice() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'synthetic notice failure'; END $$;
            CREATE TRIGGER test_coordination_notice BEFORE INSERT ON recruitment."Notifications" FOR EACH ROW EXECUTE FUNCTION recruitment.test_coordination_notice();
            """);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => Run(s => s.SendAsync(staff, staffSession, request, true, reply, "administrative reply", default)));
            Assert.False(await db.Set<StaffingMessageRecord>().AnyAsync(m => m.Id == reply));
            Assert.False(await db.AuditEvents.AnyAsync(a => a.TargetId == reply));
        }
        finally { await db.Database.ExecuteSqlRawAsync("""DROP TRIGGER test_coordination_notice ON recruitment."Notifications"; DROP FUNCTION recruitment.test_coordination_notice();"""); }
        Assert.Equal(CoordinationOutcome.Saved, (await Run(s => s.SendAsync(staff, staffSession, request, true, reply, "administrative reply", default))).Outcome);
        Assert.Equal(CoordinationOutcome.Replayed, (await Run(s => s.SendAsync(staff, staffSession, request, true, reply, "administrative reply", default))).Outcome);
        Assert.Single(await db.Notifications.Where(n => n.UserId == employer && n.Type == "Staffing.Message").ToListAsync());
        var notice = await db.Notifications.Where(n => n.UserId == employer && n.Type == "Staffing.Message").SingleAsync();
        Assert.DoesNotContain("administrative reply", notice.Body); Assert.Null(notice.ApplicationId);
        var page = (await Run(s => s.MessagesAsync(employer, employerSession, request, false, null, 1, default)))!;
        Assert.NotNull(page.Next);
        Assert.NotEqual(page.Items[0].Id, Assert.Single((await Run(s => s.MessagesAsync(employer, employerSession, request, false, page.Next, 1, default)))!.Items).Id);
        Assert.Null(await Run(s => s.MessagesAsync(employer, employerSession, foreign, false, null, 20, default)));
        Assert.Contains((await Run(s => s.IncomingAsync(staff, staffSession, null, 20, default)))!.Items, m => m.Id == message);
        // Expiry while waiting on a real session row lock must not authorize a new message.
        var staffExpiry = await db.StaffSessions.Where(s => s.Id == staffSession).Select(s => s.ExpiresAt).SingleAsync();
        var employerExpiry = await db.PublicSessions.Where(s => s.Id == employerSession).Select(s => s.AccessExpiresAt).SingleAsync();
        var lateStaffMessage = Guid.NewGuid(); var lateEmployerMessage = Guid.NewGuid();
        await AssertExpiresWhileBlockedAsync(options, now, staffExpiry,
            $"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\"={staffSession} FOR UPDATE",
            async (service, ct) => Assert.Equal(CoordinationOutcome.Forbidden,
                (await service.SendAsync(staff, staffSession, request, true, lateStaffMessage, "synthetic late staff message", ct)).Outcome));
        await AssertExpiresWhileBlockedAsync(options, now, employerExpiry,
            $"SELECT * FROM recruitment.\"PublicSessions\" WHERE \"Id\"={employerSession} FOR UPDATE",
            async (service, ct) => Assert.Equal(CoordinationOutcome.Forbidden,
                (await service.SendAsync(employer, employerSession, request, false, lateEmployerMessage, "synthetic late employer message", ct)).Outcome));
        Assert.False(await db.Set<StaffingMessageRecord>().AnyAsync(m => m.Id == lateStaffMessage || m.Id == lateEmployerMessage));
        Assert.False(await db.AuditEvents.AnyAsync(a => a.TargetId == lateStaffMessage || a.TargetId == lateEmployerMessage));
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.UserId == employer && n.Type == "Staffing.Message"));
        await db.Memberships.Where(m => m.OrganizationId == org && m.UserId == employer).ExecuteDeleteAsync();
        Assert.Null(await Run(s => s.MessagesAsync(employer, employerSession, request, false, null, 20, default)));
        var start = now.AddMinutes(10).ToOffset(TimeSpan.FromHours(3));
        var input = new InterviewInput(Guid.NewGuid(), start, 30, "Asia/Aden", "Remote", "اتصل بإدارة الربيع عبر القناة المعتمدة");
        Assert.Equal(CoordinationOutcome.Forbidden, (await Run(s => s.InviteAsync(staff, staffSession, app, input, default))).Outcome);
        db.StaffPermissions.Add(new() { UserId = staff, Permission = (int)StaffPermission.CoordinateInterviews }); await db.SaveChangesAsync();
        Assert.Equal(CoordinationOutcome.Forbidden, (await Run(s => s.InviteAsync(employer, employerSession, app, input, default))).Outcome);
        Assert.Equal(CoordinationOutcome.Invalid, (await Run(s => s.InviteAsync(staff, staffSession, app, input with { StartsAt = start.ToUniversalTime() }, default))).Outcome);
        Assert.Equal(CoordinationOutcome.Invalid, (await Run(s => s.InviteAsync(staff, staffSession, app, input with { TimeZone = "Fake/Zone" }, default))).Outcome);
        var invitations = await Task.WhenAll(Run(s => s.InviteAsync(staff, staffSession, app, input, default)), Run(s => s.InviteAsync(staff, staffSession, app, input, default)));
        Assert.Single(invitations, x => x.Outcome == CoordinationOutcome.Saved); Assert.Single(invitations, x => x.Outcome == CoordinationOutcome.Replayed);
        Assert.Equal(start.ToUniversalTime(), invitations[0].Item!.StartsAt);
        Assert.Equal(CoordinationOutcome.Invalid, (await Run(s => s.InviteAsync(staff, staffSession, app, input with { StartsAt = start.ToUniversalTime() }, default))).Outcome);
        Assert.Equal(CoordinationOutcome.Conflict, (await Run(s => s.InviteAsync(staff, staffSession, app, input with { Id = Guid.NewGuid() }, default))).Outcome);
        var original = await db.Applications.AsNoTracking().SingleAsync(a => a.Id == app);
        var anotherJob = await db.Jobs.Where(j => j.OrganizationId == org && j.Id != original.JobId && j.Status == "Published" && j.CreatedByAdminId != null).Select(j => j.Id).FirstAsync();
        var secondApp = Guid.NewGuid();
        db.Applications.Add(new() { Id = secondApp, JobId = anotherJob, OrganizationId = org, CandidateId = owner, DocumentId = original.DocumentId, Status = "Interview", Revision = 0, CreatedAt = now, UpdatedAt = now });
        await db.SaveChangesAsync();
        Assert.Equal(CoordinationOutcome.Conflict, (await Run(s => s.InviteAsync(staff, staffSession, secondApp, input with { Id = Guid.NewGuid() }, default))).Outcome);
        await db.Applications.Where(a => a.Id == secondApp).ExecuteDeleteAsync();
        Assert.Null(await Run(s => s.InterviewsAsync(other, otherSession, app, false, default)));
        Assert.Null(await Run(s => s.InterviewsAsync(employer, employerSession, app, false, default)));
        Assert.Single((await Run(s => s.InterviewsAsync(owner, session, app, false, default)))!);
        var candidateExpiry = await db.PublicSessions.Where(s => s.Id == session).Select(s => s.AccessExpiresAt).SingleAsync();
        await AssertExpiresWhileBlockedAsync(options, now, candidateExpiry,
            $"SELECT * FROM recruitment.\"PublicSessions\" WHERE \"Id\"={session} FOR UPDATE",
            async (service, ct) => Assert.Null(await service.InterviewsAsync(owner, session, app, false, ct)));

        Assert.Equal(CoordinationOutcome.NotFound, (await Run(s => s.ChangeAsync(other, otherSession, app, input.Id, false, 0, "Confirm", default))).Outcome);
        Assert.Equal(CoordinationOutcome.Conflict, (await Run(s => s.ChangeAsync(owner, session, app, input.Id, false, 0, "Cancel", default))).Outcome);
        var responses = await Task.WhenAll(Run(s => s.ChangeAsync(owner, session, app, input.Id, false, 0, "Confirm", default)), Run(s => s.ChangeAsync(owner, session, app, input.Id, false, 0, "Confirm", default)));
        Assert.Single(responses, r => r.Outcome == CoordinationOutcome.Saved); Assert.Single(responses, r => r.Outcome == CoordinationOutcome.Conflict);
        Assert.Equal(CoordinationOutcome.Conflict, (await Run(s => s.ChangeAsync(staff, staffSession, app, input.Id, true, 1, "Complete", default))).Outcome);
        Assert.Equal(CoordinationOutcome.Saved, (await Run(s => s.ChangeAsync(staff, staffSession, app, input.Id, true, 1, "Cancel", default))).Outcome);
        var history = (await Run(s => s.HistoryAsync(owner, session, app, input.Id, false, default)))!;
        Assert.Equal(new[] { "Invited", "Confirmed", "Cancelled" }, history.Select(h => h.Status));
        Assert.DoesNotContain(staff.ToString(), System.Text.Json.JsonSerializer.Serialize(history));
        var second = input with { Id = Guid.NewGuid(), StartsAt = start.AddMinutes(45) };
        Assert.Equal(CoordinationOutcome.Saved, (await Run(s => s.InviteAsync(staff, staffSession, app, second, default))).Outcome);
        Assert.Single((await Run(s => s.InterviewQueueAsync(staff, staffSession, "Invited", null, default)))!);
        Assert.Equal(2, await db.Notifications.CountAsync(n => n.UserId == owner && n.Type == "Interview.Invited"));
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.UserId == owner && n.Type == "Interview.Cancelled"));
        Assert.Equal(2, await db.Set<StaffingMessageRecord>().CountAsync(m => m.RequestId == request));
        var stats = await new AlRabee.Infrastructure.Metrics.EfRecruitmentDashboard(db, clock).StaffAsync(staff, staffSession, org, default);
        Assert.NotNull(stats); Assert.Equal(2, stats.Interviews.Total); Assert.Equal(1, stats.Interviews.Invited); Assert.Equal(1, stats.Interviews.Cancelled);
        return second.Id;
    }
    private static async Task AssertExpiresWhileBlockedAsync(DbContextOptions<AlRabeeDbContext> options,
        DateTimeOffset now, DateTimeOffset expiry, FormattableString lockSql, Func<EfCoordination, CancellationToken, Task> verify)
    {
        Assert.True(expiry > now);
        var clock = new ConcurrentClock(now);
        await using var blocker = new AlRabeeDbContext(options);
        await using var observer = new AlRabeeDbContext(options);
        await using var reader = new AlRabeeDbContext(options);
        await using var tx = await blocker.Database.BeginTransactionAsync();
        await blocker.Database.ExecuteSqlInterpolatedAsync(lockSql);
        await reader.Database.OpenConnectionAsync();
        var pid = await reader.Database.SqlQueryRaw<int>("SELECT pg_backend_pid() AS \"Value\"").SingleAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var pending = verify(new EfCoordination(reader, clock), deadline.Token);
        try
        {
            var blocked = false;
            while (!pending.IsCompleted && !deadline.IsCancellationRequested)
            {
                blocked = await observer.Database.SqlQuery<int>($"SELECT cardinality(pg_blocking_pids({pid})) AS \"Value\"").SingleAsync(deadline.Token) > 0;
                if (blocked) break;
                await Task.Delay(25, deadline.Token);
            }
            Assert.True(blocked, "Coordination request did not wait for the session row lock.");
            clock.AdvanceTo(expiry);
            await tx.CommitAsync();
            await pending;
        }
        finally
        {
            if (!pending.IsCompleted)
            {
                await tx.DisposeAsync();
                deadline.Cancel();
                try { await pending; } catch (OperationCanceledException) { }
            }
        }
    }
    private sealed class ConcurrentClock(DateTimeOffset now) : TimeProvider
    {
        private long ticks = now.UtcTicks;
        public void AdvanceTo(DateTimeOffset time) => Interlocked.Exchange(ref ticks, time.UtcTicks);
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
    }
    private sealed class MutableClock(DateTimeOffset now) : TimeProvider { public DateTimeOffset Now { get; set; } = now; public override DateTimeOffset GetUtcNow() => Now; }
}
