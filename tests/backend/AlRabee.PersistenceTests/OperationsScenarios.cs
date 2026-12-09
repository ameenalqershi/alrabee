using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Operations;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Operations;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace AlRabee.PersistenceTests;

internal static class OperationsScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Guid expired, Guid visible, DateTimeOffset now, Xunit.Abstractions.ITestOutputHelper output)
    {
        await using var db = new AlRabeeDbContext(options);
        var cfg = Options.Create(new ExpirationOptions { BatchSize = 100 }); var clock = new FixedClock(now);
        async Task<T> Run<T>(Func<ExpirationWorker, Task<T>> action)
        { await using var c = new AlRabeeDbContext(options); return await action(new(c, clock, cfg)); }
        var race = await Task.WhenAll(Run(w => w.AcquireAsync(default)), Run(w => w.AcquireAsync(default)));
        var token = Assert.Single(race, x => x.HasValue)!.Value;
        Assert.Null(await Run(w => w.ProcessAsync(Guid.NewGuid(), default)));
        // Simulate crash before completion and an expired lease using database time.
        await db.Set<WorkerLeaseRecord>().ExecuteUpdateAsync(s => s.SetProperty(w => w.LeaseUntil, DateTimeOffset.UtcNow.AddMinutes(-1)));
        var replacement = (await Run(w => w.AcquireAsync(default)))!.Value;
        Assert.Null(await Run(w => w.ProcessAsync(token, default)));
        await Run(async w => { await w.FailAsync(token, default); return true; });
        Assert.Equal(replacement, await db.Set<WorkerLeaseRecord>().Select(x => x.Token).SingleAsync());
        // Force actual database failure while inserting the system history. Entire update rolls back.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION recruitment.test_expiry_failure() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'synthetic failure'; END $$;
            CREATE TRIGGER test_expiry_failure BEFORE INSERT ON recruitment."JobHistory" FOR EACH ROW EXECUTE FUNCTION recruitment.test_expiry_failure();
            """);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => Run(w => w.ProcessAsync(replacement, default)));
            Assert.Equal("Published", await db.Jobs.Where(j => j.Id == expired).Select(j => j.Status).SingleAsync());
            await Run(async w => { await w.FailAsync(replacement, default); return true; });
            Assert.Null(await Run(w => w.AcquireAsync(default)));
            Assert.Equal(1, await db.Set<WorkerLeaseRecord>().Select(x => x.ConsecutiveFailures).SingleAsync());
        }
        finally { await db.Database.ExecuteSqlRawAsync("""DROP TRIGGER test_expiry_failure ON recruitment."JobHistory"; DROP FUNCTION recruitment.test_expiry_failure();"""); }
        await db.Set<WorkerLeaseRecord>().ExecuteUpdateAsync(s => s.SetProperty(w => w.RetryAt, DateTimeOffset.UtcNow.AddMinutes(-1)));
        var next = (await Run(w => w.AcquireAsync(default)))!.Value;
        Assert.True(await Run(w => w.ProcessAsync(next, default)) > 0);
        Assert.Equal("Closed", await db.Jobs.Where(j => j.Id == expired).Select(j => j.Status).SingleAsync());
        Assert.Equal("Published", await db.Jobs.Where(j => j.Id == visible).Select(j => j.Status).SingleAsync());
        var history = await db.Set<JobHistoryRecord>().SingleAsync(h => h.JobId == expired && h.Action == "Expire");
        Assert.Null(history.ActorUserId);
        Assert.Equal(1, await db.AuditEvents.CountAsync(a => a.TargetId == expired && a.Action == "Job.Expire"));
        await Run(async w => { await w.RunAsync(default); return true; });
        Assert.Equal(1, await db.AuditEvents.CountAsync(a => a.TargetId == expired && a.Action == "Job.Expire"));
        Assert.Equal(0, await db.Set<WorkerLeaseRecord>().Select(x => x.ConsecutiveFailures).SingleAsync());
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.AuditEvents.Where(a => a.TargetId == expired).ExecuteUpdateAsync(s => s.SetProperty(a => a.Action, "Altered")));
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.AuditEvents.Where(a => a.TargetId == expired).ExecuteDeleteAsync());
        var staff = await db.Users.Where(u => u.NormalizedEmail == "PRIVACY-STAFF@EXAMPLE.INVALID").Select(u => u.Id).SingleAsync();
        var session = Guid.NewGuid();
        db.StaffSessions.Add(new() { Id = session, UserId = staff, Digest = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)), CreatedAt = now.AddMinutes(-1), ExpiresAt = now.AddHours(1) });
        await db.SaveChangesAsync();
        var service = new EfOperationsQuery(db, clock);
        // Use a new, known-grant fixture if existing staff was already granted ReadAudit.
        await db.StaffPermissions.Where(p => p.UserId == staff && p.Permission == (int)StaffPermission.ReadAudit).ExecuteDeleteAsync();
        Assert.Null(await service.AuditAsync(staff, session, null, null, null, null, 10, default));
        db.StaffPermissions.Add(new() { UserId = staff, Permission = (int)StaffPermission.ReadAudit }); await db.SaveChangesAsync();
        var page = (await service.AuditAsync(staff, session, expired, "Job.Expire", null, null, 1, default))!;
        Assert.Null(Assert.Single(page.Items).ActorUserId);
        Assert.Null(await service.StatusAsync(staff, Guid.NewGuid(), default));
        Assert.NotNull(await service.StatusAsync(staff, session, default));
        var first = (await service.AuditAsync(staff, session, null, null, null, null, 1, default))!;
        Assert.NotNull(first.Next);
        var second = (await service.AuditAsync(staff, session, null, null, first.Next!.OccurredAt, first.Next.Id, 1, default))!;
        Assert.NotEqual(first.Items[0].Id, Assert.Single(second.Items).Id);
        await AuditPaginationScenarios.VerifyAsync(options, staff, session, now, output);
        // Keep an uncommitted revocation open; a sensitive read must wait for it,
        // then deny access without writing an Audit.Read event.
        var before = await db.AuditEvents.CountAsync(a => a.ActorUserId == staff && a.Action == "Audit.Read");
        await using (var revoker = new AlRabeeDbContext(options))
        await using (var revocation = await revoker.Database.BeginTransactionAsync())
        {
            await revoker.StaffSessions.Where(x => x.Id == session).ExecuteUpdateAsync(x => x.SetProperty(s => s.RevokedAt, now));
            await using var reader = new AlRabeeDbContext(options);
            await reader.Database.OpenConnectionAsync();
            var pid = await reader.Database.SqlQueryRaw<int>("SELECT pg_backend_pid() AS \"Value\"").SingleAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var pending = new EfOperationsQuery(reader, clock).AuditAsync(staff, session, null, null, null, null, 10, timeout.Token);
            var blocked = false;
            try
            {
                while (!timeout.IsCancellationRequested && !pending.IsCompleted)
                {
                    blocked = await db.Database.SqlQuery<int>($"SELECT cardinality(pg_blocking_pids({pid})) AS \"Value\"").SingleAsync(timeout.Token) > 0;
                    if (blocked) break;
                    await Task.Delay(25, timeout.Token);
                }
                Assert.True(blocked, "Audit read did not serialize with the session revocation.");
                await revocation.CommitAsync();
                Assert.Null(await pending);
            }
            finally
            {
                if (!pending.IsCompleted)
                {
                    await revocation.DisposeAsync();
                    timeout.Cancel();
                    try { await pending; } catch (OperationCanceledException) { }
                }
            }
        }
        Assert.Equal(before, await db.AuditEvents.CountAsync(a => a.ActorUserId == staff && a.Action == "Audit.Read"));
        Assert.Null(await service.StatusAsync(staff, session, default));
        Assert.Null(await service.AccountHistoryAsync(staff, session, Guid.NewGuid(), default));
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
}
