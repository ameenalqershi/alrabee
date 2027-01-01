using System.Security.Cryptography;
using AlRabee.Application.Applications;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Applications;
using AlRabee.Infrastructure.Applications;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Readiness;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AlRabee.PersistenceTests;

internal static class ApplicationSubmissionScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Guid[] visible, Guid hidden, DateTimeOffset now)
    {
        var directory = Path.Combine(Path.GetTempPath(), "alrabee-application-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var clock = new FixedClock(now);
            var storage = new CvStorage(Options.Create(new RuntimeDependencyOptions { Enabled = true, StorageRoot = directory }));
            await using var db = new AlRabeeDbContext(options);
            async Task<Guid> Find(string email) => await db.Users.Where(u => u.NormalizedEmail == email).Select(u => u.Id).SingleAsync();
            var candidate = await Find("PROFILE-OWNER@EXAMPLE.INVALID");
            var other = await Find("PROFILE-OTHER@EXAMPLE.INVALID");
            var employer = await Find("PROFILE-EMPLOYER@EXAMPLE.INVALID");
            async Task<Guid> Session(Guid user)
            {
                var id = Guid.NewGuid();
                db.PublicSessions.Add(new PublicSessionRecord
                {
                    Id = id,
                    UserId = user,
                    AccessDigest = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                    CreatedAt = now.AddMinutes(-1),
                    AccessExpiresAt = now.AddMinutes(15),
                    ExpiresAt = now.AddDays(1)
                });
                await db.SaveChangesAsync();
                return id;
            }
            var session = await Session(candidate);
            var otherSession = await Session(other);
            var employerSession = await Session(employer);
            async Task<Guid> Document(Guid user, string status, bool write = true)
            {
                var id = Guid.NewGuid();
                var data = "%PDF-1.7 synthetic application CV"u8.ToArray();
                if (write) await storage.WriteAsync(id, data, default);
                db.Documents.Add(new DocumentRecord
                {
                    Id = id,
                    UserId = user,
                    StorageKey = CvStorage.Key(id),
                    OriginalName = "synthetic.pdf",
                    ContentType = "application/pdf",
                    SizeBytes = data.Length,
                    CreatedAt = now
                });
                db.Set<DocumentSecurityRecord>().Add(new()
                {
                    DocumentId = id,
                    Digest = Convert.ToHexString(SHA256.HashData(data)),
                    Status = status,
                    ScannedAt = status is "Clean" or "Rejected" ? now : null
                });
                await db.SaveChangesAsync();
                return id;
            }
            var document = await Document(candidate, "Clean");
            var foreign = await Document(other, "Clean");
            var quarantine = await Document(candidate, "Quarantined");
            var missing = await Document(candidate, "Clean", false);
            async Task<SubmissionResult> Submit(Guid user, Guid auth, Guid job, Guid cv, string? letter = null)
            {
                await using var context = new AlRabeeDbContext(options);
                return await new EfCandidateApplications(context, storage, clock).SubmitAsync(user, auth, job,
                    ApplicationSubmission.Create(cv, letter, ApplicationSubmission.ConsentVersion).Value, default);
            }
            Assert.Equal(SubmissionOutcome.Forbidden, (await Submit(employer, employerSession, visible[0], document)).Outcome);
            Assert.Equal(SubmissionOutcome.Forbidden, (await Submit(candidate, otherSession, visible[0], document)).Outcome);
            Assert.Equal(SubmissionOutcome.NotFound, (await Submit(candidate, session, hidden, document)).Outcome);
            Assert.Equal(SubmissionOutcome.NotFound, (await Submit(candidate, session, Guid.NewGuid(), document)).Outcome);
            Assert.Equal(SubmissionOutcome.InvalidDocument, (await Submit(candidate, session, visible[0], foreign)).Outcome);
            Assert.Equal(SubmissionOutcome.InvalidDocument, (await Submit(candidate, session, visible[0], quarantine)).Outcome);
            Assert.Equal(SubmissionOutcome.Unavailable, (await Submit(candidate, session, visible[0], missing)).Outcome);
            Assert.Empty(await db.Applications.Where(a => a.CandidateId == candidate).ToListAsync());
            var raced = await Task.WhenAll(Submit(candidate, session, visible[0], document, "خطاب"), Submit(candidate, session, visible[0], document, "خطاب"));
            var created = Assert.Single(raced, r => r.Outcome == SubmissionOutcome.Created).Receipt!;
            var replay = Assert.Single(raced, r => r.Outcome == SubmissionOutcome.Replayed).Receipt!;
            Assert.Equal(created, replay);
            Assert.Equal(SubmissionOutcome.Conflict, (await Submit(candidate, session, visible[0], document, "different")).Outcome);
            Assert.Equal(SubmissionOutcome.Conflict, (await Submit(candidate, session, visible[0], foreign, "خطاب")).Outcome);
            var snapshot = await db.Set<ApplicationCvSnapshotRecord>().AsNoTracking().SingleAsync(x => x.ApplicationId == created.Id);
            Assert.Equal(ApplicationSubmission.ConsentVersion, snapshot.ConsentVersion);
            Assert.Equal(now, snapshot.ConsentedAt);
            Assert.Equal("synthetic.pdf", snapshot.OriginalName);
            Assert.Equal(64, snapshot.Digest.Length);
            Assert.Single(await db.StatusHistory.Where(x => x.ApplicationId == created.Id && x.ToStatus == "Submitted").ToListAsync());
            Assert.Single(await db.AuditEvents.Where(x => x.TargetId == created.Id && x.Action == "Application.Submitted").ToListAsync());
            var ev = await db.Set<ApplicationOutboxRecord>().SingleAsync(x => x.ApplicationId == created.Id);
            Assert.Null(ev.ProcessedAt);
            Assert.Equal("Application.Submitted", ev.EventType);
            Assert.Equal(1, await db.Applications.CountAsync(x => x.CandidateId == candidate && x.JobId == visible[0]));
            await using (var context = new AlRabeeDbContext(options))
            {
                var docs = new EfCandidateDocuments(context, storage, new CleanScanner(), clock);
                Assert.Equal(CvWriteOutcome.InUse, await docs.DeleteAsync(candidate, document, default));
                Assert.Equal(CvWriteOutcome.InUse, (await docs.ReplaceAsync(candidate, document, "new.pdf", "%PDF-1.7 new"u8.ToArray(), default)).Outcome);
            }
            await db.Jobs.Where(j => j.Id == visible[0]).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Closed"));
            Assert.Equal(SubmissionOutcome.Replayed, (await Submit(candidate, session, visible[0], document, "خطاب")).Outcome);
            Assert.Equal(SubmissionOutcome.NotFound, (await Submit(other, otherSession, visible[0], foreign)).Outcome);
            await db.Jobs.Where(j => j.Id == visible[0]).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Published"));
            // A withdrawn application is final: an identical resubmission is a conflict, not a replayed success.
            await db.Applications.Where(a => a.Id == created.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Withdrawn"));
            Assert.Equal(SubmissionOutcome.Conflict, (await Submit(candidate, session, visible[0], document, "خطاب")).Outcome);
            await db.Applications.Where(a => a.Id == created.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Submitted"));
            // Competing close commits before the submission can acquire the locked job row.
            await using (var closer = new AlRabeeDbContext(options))
            await using (var tx = await closer.Database.BeginTransactionAsync())
            {
                await closer.Jobs.Where(j => j.Id == visible[1]).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Closed"));
                var pending = Submit(other, otherSession, visible[1], foreign);
                await tx.CommitAsync();
                Assert.Equal(SubmissionOutcome.NotFound, (await pending).Outcome);
            }
            await db.Jobs.Where(j => j.Id == visible[1]).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Published"));
            // Additional synthetic receipts, removed before the lifecycle scenarios.
            var org = await db.Jobs.Where(j => j.Id == visible[1]).Select(j => j.OrganizationId).SingleAsync();
            var second = Guid.NewGuid();
            var third = Guid.NewGuid();
            var outside = Guid.NewGuid();
            db.Applications.AddRange(
                new ApplicationRecord { Id = second, JobId = visible[1], OrganizationId = org, CandidateId = candidate, DocumentId = document, Status = "Review", Revision = 1, CreatedAt = now, UpdatedAt = now },
                new ApplicationRecord { Id = third, JobId = visible[2], OrganizationId = org, CandidateId = candidate, DocumentId = document, Status = "Rejected", Revision = 2, CreatedAt = now.AddMinutes(-1), UpdatedAt = now },
                new ApplicationRecord { Id = outside, JobId = visible[1], OrganizationId = org, CandidateId = other, DocumentId = foreign, Status = "Submitted", CreatedAt = now, UpdatedAt = now });
            await db.SaveChangesAsync();
            var listing = new EfApplicationLifecycle(db, clock);
            var all = (await listing.ListCandidateAsync(candidate, session, null, null, null, 20, default))!;
            Assert.Equal(3, all.Items.Count);
            Assert.Equal(third, all.Items[^1].Id);
            Assert.Null(all.Next);
            Assert.DoesNotContain(all.Items, x => x.Id == outside);
            Assert.All(all.Items, x => { Assert.Equal("Available", x.Availability); Assert.NotNull(x.JobTitle); });
            var first = (await listing.ListCandidateAsync(candidate, session, null, null, null, 1, default))!;
            Assert.NotNull(first.Next);
            var next = (await listing.ListCandidateAsync(candidate, session, null, first.Next.CreatedAt, first.Next.Id, 1, default))!;
            Assert.NotNull(next.Next);
            var last = (await listing.ListCandidateAsync(candidate, session, null, next.Next.CreatedAt, next.Next.Id, 1, default))!;
            Assert.Null(last.Next);
            Assert.Equal(all.Items.Select(x => x.Id), first.Items.Concat(next.Items).Concat(last.Items).Select(x => x.Id));
            Assert.Equal(second, Assert.Single((await listing.ListCandidateAsync(candidate, session, "Review", null, null, 20, default))!.Items).Id);
            Assert.Empty((await listing.ListCandidateAsync(candidate, session, "Accepted", null, null, 20, default))!.Items);
            Assert.Equal(outside, Assert.Single((await listing.ListCandidateAsync(other, otherSession, null, null, null, 20, default))!.Items).Id);
            Assert.Null(await listing.ListCandidateAsync(candidate, otherSession, null, null, null, 20, default));
            Assert.Null(await listing.ListCandidateAsync(employer, employerSession, null, null, null, 20, default));
            await db.Jobs.Where(j => j.Id == visible[1]).ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, "Closed"));
            var unavailable = Assert.Single((await listing.ListCandidateAsync(candidate, session, "Review", null, null, 20, default))!.Items);
            Assert.Equal(second, unavailable.Id); Assert.Equal("Unavailable", unavailable.Availability); Assert.Null(unavailable.JobTitle);
            await db.Jobs.Where(j => j.Id == visible[1]).ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, "Published"));
            await db.Applications.Where(a => a.Id == second || a.Id == third || a.Id == outside).ExecuteDeleteAsync();
            db.ChangeTracker.Clear();
            await ApplicationLifecycleScenarios.VerifyAsync(options, storage, created.Id, candidate, session, other, otherSession, employer, employerSession, now);
            await NotificationScenarios.VerifyAsync(options, created.Id, candidate, session, other, otherSession, employer, employerSession, now);
            await ModerationScenarios.VerifyAsync(options, visible, hidden, candidate, session, other, otherSession, employer, employerSession, now);
            await PrivacyScenarios.VerifyAsync(options, storage, directory, created.Id, candidate, session, other, otherSession, document, quarantine, now);
            await db.PublicSessions.Where(s => s.Id == session).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now));
            Assert.Equal(SubmissionOutcome.Forbidden, (await Submit(candidate, session, visible[2], document)).Outcome);
            Assert.Null(await listing.ListCandidateAsync(candidate, session, null, null, null, 20, default));
            Assert.Equal(4, await db.Set<ApplicationOutboxRecord>().CountAsync(x => x.ApplicationId == created.Id));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    { public override DateTimeOffset GetUtcNow() => now; }
    private sealed class CleanScanner : ICvScanner
    { public Task<CvScanOutcome> ScanAsync(ReadOnlyMemory<byte> content, CancellationToken ct) => Task.FromResult(CvScanOutcome.Clean); }
}
