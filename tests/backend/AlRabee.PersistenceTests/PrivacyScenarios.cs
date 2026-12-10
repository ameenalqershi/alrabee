using System.Security.Cryptography;
using System.Text.Json;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Privacy;
using AlRabee.Infrastructure.Moderation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace AlRabee.PersistenceTests;

internal static class PrivacyScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, CvStorage storage, string directory, Guid app, Guid owner, Guid session, Guid other, Guid otherSession, Guid document, Guid quarantine, DateTimeOffset now)
    {
        await using var db = new AlRabeeDbContext(options);
        var staff = Guid.NewGuid(); var staffSession = Guid.NewGuid();
        db.Users.Add(new UserRecord { Id = staff, NormalizedEmail = "PRIVACY-STAFF@EXAMPLE.INVALID", DisplayName = "Synthetic", EmailConfirmed = true, CreatedAt = now });
        db.StaffAccounts.Add(new StaffAccountRecord { UserId = staff, Enabled = true, PasswordHash = "synthetic", ProtectedTotpSeed = "synthetic" });
        db.StaffSessions.Add(new StaffSessionRecord { Id = staffSession, UserId = staff, Digest = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), CreatedAt = now.AddMinutes(-1), ExpiresAt = now.AddHours(1) });
        await db.SaveChangesAsync();
        var clock = new MutableClock(now); var protector = new EphemeralDataProtectionProvider();
        async Task<T> Run<T>(Func<EfPrivacyService, Task<T>> work)
        { await using var context = new AlRabeeDbContext(options); return await work(new EfPrivacyService(context, new EfCandidateDocuments(context, storage, new CleanScanner(), clock), protector, clock)); }
        await db.PublicAccounts.Where(a => a.UserId == owner).ExecuteUpdateAsync(q => q.SetProperty(a => a.PhoneNumber, "+12025550100"));
        var export = await Run(s => s.ExportAsync(owner, session, default));
        Assert.NotNull(export);
        using var json = JsonDocument.Parse(export.Content);
        Assert.Equal(owner, json.RootElement.GetProperty("account").GetProperty("Id").GetGuid());
        Assert.Equal("+12025550100", json.RootElement.GetProperty("account").GetProperty("PhoneNumber").GetString());
        Assert.Contains(app.ToString(), System.Text.Encoding.UTF8.GetString(export.Content));
        Assert.DoesNotContain(other.ToString(), System.Text.Encoding.UTF8.GetString(export.Content));
        Assert.DoesNotContain("PasswordHash", System.Text.Encoding.UTF8.GetString(export.Content));
        Assert.DoesNotContain("StorageKey", System.Text.Encoding.UTF8.GetString(export.Content));
        Assert.Null(await Run(s => s.ExportAsync(owner, otherSession, default)));
        Assert.Null(await Run(s => s.IssueCvTicketAsync(owner, session, quarantine, default)));
        var ticket = await Run(s => s.IssueCvTicketAsync(owner, session, document, default)); Assert.NotNull(ticket);
        Assert.NotNull(await Run(s => s.RedeemCvTicketAsync(owner, session, ticket, default)));
        Assert.Null(await Run(s => s.RedeemCvTicketAsync(other, otherSession, ticket, default)));
        Assert.Null(await Run(s => s.RedeemCvTicketAsync(owner, session, ticket + "tampered", default)));
        clock.Now = now.AddMinutes(3);
        Assert.Null(await Run(s => s.RedeemCvTicketAsync(owner, session, ticket, default)));
        clock.Now = now;
        var id = Guid.NewGuid();
        var race = await Task.WhenAll(Run(s => s.RequestAsync(owner, session, id, default)), Run(s => s.RequestAsync(owner, session, id, default)));
        Assert.Single(race, x => x.Outcome == "Saved"); Assert.Single(race, x => x.Outcome == "Replayed");
        Assert.Equal("Conflict", (await Run(s => s.RequestAsync(owner, session, Guid.NewGuid(), default))).Outcome);
        Assert.Null(await Run(s => s.ListAsync(staff, staffSession, default)));
        Assert.Equal("Forbidden", (await Run(s => s.DecideAsync(staff, staffSession, id, 0, true, "reviewed", default))).Outcome);
        db.StaffPermissions.AddRange(new[] { StaffPermission.ManagePrivacy, StaffPermission.ManageUsers, StaffPermission.ManageApplications, StaffPermission.ReadCandidateDocuments }.Select(p => new StaffPermissionRecord { UserId = staff, Permission = (int)p }));
        await db.SaveChangesAsync();
        Assert.Equal(owner, Assert.Single((await Run(s => s.ListAsync(staff, staffSession, default)))!).UserId);
        Assert.Equal("Conflict", (await Run(s => s.DecideAsync(staff, staffSession, id, 1, true, "stale", default))).Outcome);
        await using (var context = new AlRabeeDbContext(options))
        {
            var docs = new EfCandidateDocuments(context, storage, new CleanScanner(), clock);
            Assert.NotNull(await docs.DownloadStaffAsync(staff, staffSession, document, default));
            Assert.Null(await docs.DownloadStaffAsync(staff, staffSession, quarantine, default));
        }
        // Test the ticket expiration boundary during real contention, independent of session expiry.
        var delayedClock = new ConcurrentClock(now);
        await AssertBlockedAsync(options,
            async c => { await c.Database.ExecuteSqlInterpolatedAsync($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\"={owner} FOR UPDATE"); },
            async (reader, ct) =>
            {
                var privacy = new EfPrivacyService(reader, new EfCandidateDocuments(reader, storage, new CleanScanner(), delayedClock), protector, delayedClock);
                Assert.Null(await privacy.RedeemCvTicketAsync(owner, session, ticket, ct));
            }, () => delayedClock.AdvanceTo(now.AddMinutes(2)));
        // Extra synthetic sessions isolate revocation tests from the rest of the fixture.
        var publicTest = Guid.NewGuid(); var staffTest = Guid.NewGuid(); var cvTest = Guid.NewGuid(); var opsTest = Guid.NewGuid();
        db.PublicSessions.Add(new() { Id = publicTest, UserId = owner, AccessDigest = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), CreatedAt = now.AddMinutes(-1), AccessExpiresAt = now.AddMinutes(15), ExpiresAt = now.AddDays(1) });
        db.StaffSessions.AddRange(new[] { staffTest, cvTest, opsTest }.Select(x => new StaffSessionRecord { Id = x, UserId = staff, Digest = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), CreatedAt = now.AddMinutes(-1), ExpiresAt = now.AddHours(1) }));
        await db.SaveChangesAsync();
        var exports = await db.AuditEvents.CountAsync(a => a.ActorUserId == owner && a.Action == "Privacy.Exported");
        var downloads = await db.AuditEvents.CountAsync(a => a.ActorUserId == staff && a.Action == "Staff.CvDownloaded");
        await AssertBlockedAsync(options,
            async c => { await c.PublicSessions.Where(x => x.Id == publicTest).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now)); },
            async (reader, ct) => Assert.Null(await new EfPrivacyService(reader, new EfCandidateDocuments(reader, storage, new CleanScanner(), clock), protector, clock).ExportAsync(owner, publicTest, ct)));
        await AssertBlockedAsync(options,
            async c => { await c.StaffSessions.Where(x => x.Id == staffTest).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now)); },
            async (reader, ct) => Assert.Null(await new EfPrivacyService(reader, new EfCandidateDocuments(reader, storage, new CleanScanner(), clock), protector, clock).ListAsync(staff, staffTest, ct)));
        await AssertBlockedAsync(options,
            async c => { await c.StaffSessions.Where(x => x.Id == cvTest).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now)); },
            async (reader, ct) => Assert.Null(await new EfCandidateDocuments(reader, storage, new CleanScanner(), clock).DownloadStaffAsync(staff, cvTest, document, ct)));
        // Exercise the same wrapped PostgreSQL 40001 branch on repeatable-read operations status.
        db.StaffPermissions.Add(new() { UserId = staff, Permission = (int)StaffPermission.ReadAudit });
        await db.SaveChangesAsync();
        Assert.NotNull(await new AlRabee.Infrastructure.Operations.EfOperationsQuery(db, clock).StatusAsync(staff, opsTest, default));
        await AssertBlockedAsync(options,
            async c => { await c.StaffSessions.Where(x => x.Id == opsTest).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now)); },
            async (reader, ct) => Assert.Null(await new AlRabee.Infrastructure.Operations.EfOperationsQuery(reader, clock).StatusAsync(staff, opsTest, ct)));
        Assert.Equal(exports, await db.AuditEvents.CountAsync(a => a.ActorUserId == owner && a.Action == "Privacy.Exported"));
        Assert.Equal(downloads, await db.AuditEvents.CountAsync(a => a.ActorUserId == staff && a.Action == "Staff.CvDownloaded"));
        var access = await db.PublicSessions.Where(s => s.Id == session).Select(s => s.AccessDigest).SingleAsync();
        Assert.Equal("Saved", (await Run(s => s.DecideAsync(staff, staffSession, id, 0, true, "reviewed", default))).Outcome);
        Assert.Null(await db.PublicAccounts.Where(a => a.UserId == owner).Select(a => a.PhoneNumber).SingleAsync());
        Assert.Null(await new EfPublicSessionStore(db).AuthenticateAsync(access, now, default));
        Assert.Null(await Run(s => s.RedeemCvTicketAsync(owner, session, ticket, default)));
        var erased = await db.PublicAccounts.AsNoTracking().SingleAsync(a => a.UserId == owner);
        Assert.True(erased.Erased && erased.Suspended);
        Assert.Equal("Conflict".ToUpperInvariant(), (await new EfPlatformModeration(db, clock).ChangeAccountAsync(staff, staffSession, owner, erased.ModerationRevision, false, "reinstate", default)).Outcome.ToString().ToUpperInvariant());
        Assert.True(await db.Applications.AnyAsync(a => a.Id == app && a.DocumentId == document));
        Assert.False(await db.Profiles.AnyAsync(p => p.UserId == owner));
        Assert.False(await db.Notifications.AnyAsync(n => n.UserId == owner));
        var orphan = Guid.NewGuid(); await storage.WriteAsync(orphan, "%PDF-1.7 orphan"u8.ToArray(), default);
        File.SetLastWriteTimeUtc(Path.Combine(directory, CvStorage.Key(orphan)), now.AddDays(-4).UtcDateTime);
        var young = Guid.NewGuid(); await storage.WriteAsync(young, "%PDF-1.7 young"u8.ToArray(), default);
        File.SetLastWriteTimeUtc(Path.Combine(directory, CvStorage.Key(young)), now.UtcDateTime);
        var additional = Enumerable.Range(0, 7).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var extra in additional)
        {
            await storage.WriteAsync(extra, "%PDF-1.7 orphan"u8.ToArray(), default);
            File.SetLastWriteTimeUtc(Path.Combine(directory, CvStorage.Key(extra)), now.AddDays(-4).UtcDateTime);
        }
        var orphans = additional.Append(orphan).ToArray();
        File.SetLastWriteTimeUtc(Path.Combine(directory, CvStorage.Key(document)), now.AddDays(-400).UtcDateTime);
        var directoryLookalike = Directory.CreateDirectory(Path.Combine(directory, CvStorage.Key(Guid.NewGuid())));
        Directory.SetLastWriteTimeUtc(directoryLookalike.FullName, now.AddDays(-4).UtcDateTime);
        for (var i = 0; i < 5; i++) File.WriteAllText(Path.Combine(directory, $"synthetic-unrelated-{i}"), "synthetic");
        using var cursor = new OrphanScanCursor();
        var policy = Options.Create(new PrivacyRetentionOptions { BatchSize = 1, OrphanScanLimit = 2 });
        int remaining = orphans.Length;
        for (var i = 0; i < 150 && remaining > 0; i++)
        {
            await new AttachmentRetention(db, storage, policy, clock, cursor).SweepAsync(default);
            var next = orphans.Count(x => File.Exists(Path.Combine(directory, CvStorage.Key(x))));
            Assert.InRange(remaining - next, 0, 1);
            remaining = next;
        }
        Assert.Equal(0, remaining);
        Assert.True(Directory.Exists(directoryLookalike.FullName));
        for (var i = 0; i < 5; i++) Assert.True(File.Exists(Path.Combine(directory, $"synthetic-unrelated-{i}")));
        // Finish the bounded tombstone queue independently of the orphan cursor.
        for (var i = 0; i < 20 && File.Exists(Path.Combine(directory, CvStorage.Key(quarantine))); i++)
            await new AttachmentRetention(db, storage, policy, clock, cursor).SweepAsync(default);
        Assert.False(File.Exists(Path.Combine(directory, CvStorage.Key(orphan))));
        Assert.True(File.Exists(Path.Combine(directory, CvStorage.Key(young))));
        Assert.False(File.Exists(Path.Combine(directory, CvStorage.Key(quarantine))));
        Assert.True(File.Exists(Path.Combine(directory, CvStorage.Key(document))));
        Assert.NotNull(await db.Set<DocumentSecurityRecord>().Where(s => s.DocumentId == quarantine).Select(s => s.BytesErasedAt).SingleAsync());
    }
    private static async Task AssertBlockedAsync(DbContextOptions<AlRabeeDbContext> options,
        Func<AlRabeeDbContext, Task> acquire, Func<AlRabeeDbContext, CancellationToken, Task> verify, Action? beforeCommit = null)
    {
        await using var blocker = new AlRabeeDbContext(options);
        await using var observer = new AlRabeeDbContext(options);
        await using var reader = new AlRabeeDbContext(options);
        await using var tx = await blocker.Database.BeginTransactionAsync();
        await acquire(blocker);
        await reader.Database.OpenConnectionAsync();
        var pid = await reader.Database.SqlQueryRaw<int>("SELECT pg_backend_pid() AS \"Value\"").SingleAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var pending = verify(reader, deadline.Token);
        try
        {
            var blocked = false;
            while (!pending.IsCompleted && !deadline.IsCancellationRequested)
            {
                blocked = await observer.Database.SqlQuery<int>($"SELECT cardinality(pg_blocking_pids({pid})) AS \"Value\"").SingleAsync(deadline.Token) > 0;
                if (blocked) break;
                await Task.Delay(25, deadline.Token);
            }
            Assert.True(blocked, "Privacy request did not wait on its authorization lock.");
            beforeCommit?.Invoke();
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
    private sealed class CleanScanner : ICvScanner { public Task<CvScanOutcome> ScanAsync(ReadOnlyMemory<byte> content, CancellationToken ct) => Task.FromResult(CvScanOutcome.Clean); }
}
