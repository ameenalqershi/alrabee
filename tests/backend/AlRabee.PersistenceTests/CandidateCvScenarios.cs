using System.Security.Cryptography;
using AlRabee.Application.Candidates;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Authorization;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Readiness;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AlRabee.PersistenceTests;

internal static class CandidateCvScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        var directory = Path.Combine(Path.GetTempPath(), "alrabee-cv-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var clock = new MutableClock();
            var passwords = new IdentityPasswordCredentialService();
            var tokens = new EmailVerificationTokens(clock);
            var protector = new EphemeralDataProtectionProvider();
            var storage = new CvStorage(Options.Create(new RuntimeDependencyOptions { Enabled = true, StorageRoot = directory }));
            var scanner = new Scanner();
            const string password = "synthetic document passphrase";
            async Task<Guid> Register(string email, string kind)
            {
                await using var db = new AlRabeeDbContext(options);
                var result = await new RegistrationService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), passwords, tokens)
                    .RegisterAsync(email, "Synthetic", kind, password);
                Assert.True(await new ConfirmEmailService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), tokens, passwords, clock)
                    .ConfirmAsync(result.Value.DeliveryToken!.Secret, password));
                return await db.Users.Where(x => x.NormalizedEmail == email.ToUpperInvariant()).Select(x => x.Id).SingleAsync();
            }
            var owner = await Register("cv-owner@example.invalid", "Candidate");
            var other = await Register("cv-other@example.invalid", "Candidate");
            var employer = await Register("cv-employer@example.invalid", "Employer");
            var data = "%PDF-1.7 synthetic document"u8.ToArray();

            async Task<CvWriteResult> Upload(Guid actor, string name, byte[] bytes)
            {
                await using var db = new AlRabeeDbContext(options);
                return await new EfCandidateDocuments(db, storage, scanner, clock).UploadAsync(actor, name, bytes, default);
            }
            async Task<CvDownload?> Download(Guid actor, Guid id)
            {
                await using var db = new AlRabeeDbContext(options);
                return await new EfCandidateDocuments(db, storage, scanner, clock).DownloadAsync(actor, id, default);
            }
            Assert.Equal(CvWriteOutcome.Invalid, (await Upload(owner, "../cv.pdf", data)).Outcome);
            Assert.Equal(CvWriteOutcome.Invalid, (await Upload(owner, "cv.pdf", "invalid"u8.ToArray())).Outcome);
            Assert.Equal(CvWriteOutcome.Forbidden, (await Upload(employer, "cv.pdf", data)).Outcome);
            var quarantined = (await Upload(owner, "سيرة ذاتية.pdf", data)).Document!;
            Assert.Equal("Quarantined", quarantined.Status);
            Assert.Null(await Download(owner, quarantined.Id));
            scanner.Outcome = CvScanOutcome.Clean;
            await using var db = new AlRabeeDbContext(options);
            var documents = new EfCandidateDocuments(db, storage, scanner, clock);
            Assert.Equal(CvWriteOutcome.NotFound, (await documents.RescanAsync(other, quarantined.Id, default)).Outcome);
            // Rescan in a fresh context to avoid stale tracked records.
            await using (var scanDb = new AlRabeeDbContext(options))
            {
                var rescanned = await new EfCandidateDocuments(scanDb, storage, scanner, clock).RescanAsync(owner, quarantined.Id, default);
                Assert.Equal("Clean", rescanned.Document!.Status);
            }
            Assert.Equal(data, (await Download(owner, quarantined.Id))!.Content);
            Assert.Null(await Download(other, quarantined.Id));
            Assert.Null(await Download(employer, quarantined.Id));
            Assert.Empty((await documents.ListAsync(other, default))!);
            Assert.Null(await documents.ListAsync(employer, default));
            scanner.Outcome = CvScanOutcome.Infected;
            var rejected = (await Upload(owner, "infected.pdf", data)).Document!;
            Assert.Equal("Rejected", rejected.Status);
            Assert.Null(await Download(owner, rejected.Id));
            Assert.Equal(CvWriteOutcome.NotFound, await documents.DeleteAsync(other, quarantined.Id, default));

            var staffSeed = RandomNumberGenerator.GetBytes(20);
            var staffId = await new StaffProvisioning(db, passwords, protector, clock).CreateAsync(
                "cv-staff@example.invalid", "Staff", password, staffSeed,
                TotpVerifier.Generate(staffSeed, clock.Now.ToUnixTimeSeconds() / 30), [StaffPermission.ReadCandidateDocuments]);
            clock.Now = clock.Now.AddSeconds(30);
            var auth = new EfStaffAuthentication(db, passwords, new LoginTimingCredential(passwords), protector, clock);
            var grant = (await auth.LoginAsync("cv-staff@example.invalid", password, TotpVerifier.Generate(staffSeed, clock.Now.ToUnixTimeSeconds() / 30)))!;
            Assert.Null(await documents.DownloadStaffAsync(staffId, Guid.NewGuid(), quarantined.Id, default));
            Assert.Null(await documents.DownloadStaffAsync(employer, grant.Identity.SessionId, quarantined.Id, default));
            Assert.Null(await documents.DownloadStaffAsync(staffId, grant.Identity.SessionId, rejected.Id, default));
            Assert.Null(await documents.DownloadStaffAsync(staffId, grant.Identity.SessionId, quarantined.Id, default));
            Assert.False(await db.AuditEvents.AnyAsync(x => x.ActorUserId == staffId && x.TargetId == quarantined.Id && x.Action == "Staff.CvDownloaded"));

            scanner.Outcome = CvScanOutcome.Unavailable;
            async Task<CvWriteResult> Replace(Guid actor, Guid id)
            {
                await using var context = new AlRabeeDbContext(options);
                return await new EfCandidateDocuments(context, storage, scanner, clock).ReplaceAsync(actor, id, "replacement.pdf", data, default);
            }
            Assert.Equal(CvWriteOutcome.NotFound, (await Replace(other, quarantined.Id)).Outcome);
            Assert.Equal(CvWriteOutcome.Unavailable, (await Replace(owner, quarantined.Id)).Outcome);
            Assert.NotNull(await Download(owner, quarantined.Id));
            scanner.Outcome = CvScanOutcome.Clean;
            var replacement = (await Replace(owner, quarantined.Id)).Document!;
            Assert.Equal("Clean", replacement.Status);
            Assert.Null(await Download(owner, quarantined.Id));
            Assert.False(File.Exists(Path.Combine(directory, CvStorage.Key(quarantined.Id))));
            Assert.NotNull(await Download(owner, replacement.Id));

            // A document referenced by an application must stay available.
            var job = await db.Jobs.AsNoTracking().FirstAsync(x => x.Status == "Published");
            var application = new AlRabee.Infrastructure.Persistence.Records.Applications.ApplicationRecord
            {
                Id = Guid.NewGuid(),
                CandidateId = owner,
                OrganizationId = job.OrganizationId,
                JobId = job.Id,
                DocumentId = replacement.Id,
                Status = "Submitted",
                CreatedAt = clock.Now,
                UpdatedAt = clock.Now
            };
            db.Applications.Add(application);
            await db.SaveChangesAsync();
            Assert.Equal(CvWriteOutcome.InUse, await documents.DeleteAsync(owner, replacement.Id, default));
            Assert.Equal(CvWriteOutcome.InUse, (await Replace(owner, replacement.Id)).Outcome);
            db.Applications.Remove(application);
            await db.SaveChangesAsync();

            // Integrity checks reject tampering even after a clean scan.
            await File.WriteAllBytesAsync(Path.Combine(directory, CvStorage.Key(replacement.Id)), "%PDF-1.7 modified document"u8.ToArray());
            Assert.Null(await Download(owner, replacement.Id));
            Assert.Equal(CvWriteOutcome.Saved, await documents.DeleteAsync(owner, replacement.Id, default));
            Assert.False(File.Exists(Path.Combine(directory, CvStorage.Key(replacement.Id))));
            Assert.Null(await Download(owner, replacement.Id));
            Assert.Equal(CvWriteOutcome.Saved, await documents.DeleteAsync(owner, rejected.Id, default));
            Assert.Empty((await documents.ListAsync(owner, default))!);
        }
        finally { Directory.Delete(directory, true); }
    }

    private sealed class Scanner : ICvScanner
    {
        public CvScanOutcome Outcome { get; set; } = CvScanOutcome.Unavailable;
        public Task<CvScanOutcome> ScanAsync(ReadOnlyMemory<byte> content, CancellationToken ct) => Task.FromResult(Outcome);
    }

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
