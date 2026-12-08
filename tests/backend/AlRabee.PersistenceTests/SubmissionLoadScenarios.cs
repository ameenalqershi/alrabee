using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using AlRabee.Application.Applications;
using AlRabee.Domain.Applications;
using AlRabee.Infrastructure.Applications;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Jobs;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Readiness;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AlRabee.PersistenceTests;

internal static class SubmissionLoadScenarios
{
    private sealed record Fixture(Guid User, Guid Session, Guid Document);
    private sealed record Sample(string Kind, double Milliseconds);

    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, DateTimeOffset now,
        Guid job, Guid hidden, Xunit.Abstractions.ITestOutputHelper output)
    {
        const int rounds = 3, usersPerRound = 32, concurrency = 16;
        var directory = Directory.CreateTempSubdirectory("alrabee-load-").FullName;
        try
        {
            var storage = new CvStorage(Options.Create(new RuntimeDependencyOptions { Enabled = true, StorageRoot = directory }));
            var clock = new FixedClock(now);
            var bytes = "%PDF-1.7 synthetic load fixture"u8.ToArray();
            var digest = Convert.ToHexString(SHA256.HashData(bytes));
            var fixtures = new List<Fixture>();
            using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            var ct = deadline.Token;
            await using var verify = new AlRabeeDbContext(options);
            for (var i = 0; i < rounds * usersPerRound; i++)
            {
                var f = new Fixture(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
                fixtures.Add(f);
                var email = $"load-{f.User:N}@example.invalid";
                verify.Users.Add(new UserRecord { Id = f.User, NormalizedEmail = email.ToUpperInvariant(), DisplayName = "Synthetic load candidate", EmailConfirmed = true, CreatedAt = now });
                verify.PublicAccounts.Add(new PublicAccountRecord { UserId = f.User, Email = email, Kind = "Candidate" });
                verify.PublicSessions.Add(new PublicSessionRecord { Id = f.Session, UserId = f.User, AccessDigest = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), CreatedAt = now.AddMinutes(-1), AccessExpiresAt = now.AddHours(1), ExpiresAt = now.AddDays(1) });
                verify.Documents.Add(new DocumentRecord { Id = f.Document, UserId = f.User, StorageKey = CvStorage.Key(f.Document), OriginalName = "synthetic.pdf", ContentType = "application/pdf", SizeBytes = bytes.Length, CreatedAt = now });
                verify.Set<DocumentSecurityRecord>().Add(new DocumentSecurityRecord { DocumentId = f.Document, Digest = digest, Status = "Clean", ScannedAt = now });
                await storage.WriteAsync(f.Document, bytes, ct);
            }
            await verify.SaveChangesAsync(ct);
            verify.ChangeTracker.Clear();
            var samples = new ConcurrentBag<Sample>();
            var receipts = new ConcurrentBag<(Guid User, SubmissionOutcome Outcome, Guid Application)>();
            var wall = Stopwatch.StartNew();
            for (var round = 0; round < rounds; round++)
            {
                var batch = fixtures.Skip(round * usersPerRound).Take(usersPerRound).ToArray();
                // Two exact requests race for each candidate, with hidden-resource and read traffic.
                await Parallel.ForEachAsync(Enumerable.Range(0, batch.Length * 4),
                    new ParallelOptions { MaxDegreeOfParallelism = concurrency, CancellationToken = ct },
                    async (i, token) =>
                    {
                        var f = batch[i / 4];
                        await using var db = new AlRabeeDbContext(options);
                        var start = Stopwatch.GetTimestamp();
                        if (i % 4 == 3)
                        {
                            Assert.NotNull(await new EfPublicJobDetail(db, clock).ReadAsync(job, token));
                            samples.Add(new("Read", Stopwatch.GetElapsedTime(start).TotalMilliseconds));
                            return;
                        }
                        var result = await new EfCandidateApplications(db, storage, clock).SubmitAsync(f.User, f.Session,
                            i % 4 == 2 ? hidden : job, ApplicationSubmission.Create(f.Document, "Synthetic", ApplicationSubmission.ConsentVersion).Value, token);
                        if (i % 4 == 2)
                        {
                            Assert.Equal(SubmissionOutcome.NotFound, result.Outcome);
                            Assert.Null(result.Receipt);
                        }
                        else
                        {
                            Assert.Contains(result.Outcome, new[] { SubmissionOutcome.Created, SubmissionOutcome.Replayed });
                            Assert.NotNull(result.Receipt);
                            receipts.Add((f.User, result.Outcome, result.Receipt.Id));
                        }
                        samples.Add(new(result.Outcome.ToString(), Stopwatch.GetElapsedTime(start).TotalMilliseconds));
                    });
                // Mismatched retry after commit must never replace the existing application or consent.
                await Parallel.ForEachAsync(batch, new ParallelOptions { MaxDegreeOfParallelism = concurrency, CancellationToken = ct },
                    async (f, token) =>
                    {
                        await using var db = new AlRabeeDbContext(options);
                        var start = Stopwatch.GetTimestamp();
                        var result = await new EfCandidateApplications(db, storage, clock).SubmitAsync(f.User, f.Session, job,
                            ApplicationSubmission.Create(f.Document, "Changed synthetic", ApplicationSubmission.ConsentVersion).Value, token);
                        Assert.Equal(SubmissionOutcome.Conflict, result.Outcome);
                        Assert.Null(result.Receipt);
                        samples.Add(new("Conflict", Stopwatch.GetElapsedTime(start).TotalMilliseconds));
                    });
            }
            wall.Stop();
            var users = fixtures.Select(f => f.User).ToArray();
            var rows = await verify.Applications.AsNoTracking().Where(a => users.Contains(a.CandidateId)).ToListAsync(ct);
            Assert.Equal(users.Length, rows.Count);
            Assert.All(rows, row =>
            {
                Assert.Equal(job, row.JobId);
                Assert.Equal("Synthetic", row.CoverLetter);
                Assert.Equal("Submitted", row.Status);
                Assert.Equal(0L, row.Revision);
                var pair = receipts.Where(x => x.User == row.CandidateId).ToArray();
                Assert.Equal(2, pair.Length);
                Assert.Single(pair, x => x.Outcome == SubmissionOutcome.Created);
                Assert.Single(pair, x => x.Outcome == SubmissionOutcome.Replayed);
                Assert.All(pair, x => Assert.Equal(row.Id, x.Application));
            });
            var ids = rows.Select(a => a.Id).ToArray();
            var snapshots = await verify.Set<ApplicationCvSnapshotRecord>().AsNoTracking().Where(s => ids.Contains(s.ApplicationId)).ToListAsync(ct);
            Assert.Equal(users.Length, snapshots.Count);
            Assert.All(snapshots, s => { Assert.Equal(digest, s.Digest); Assert.Equal(ApplicationSubmission.ConsentVersion, s.ConsentVersion); });
            var histories = await verify.StatusHistory.AsNoTracking().Where(h => ids.Contains(h.ApplicationId)).ToListAsync(ct);
            Assert.Equal(users.Length, histories.Count);
            Assert.All(histories, h => Assert.Equal("Submitted", h.ToStatus));
            Assert.Equal(users.Length, await verify.AuditEvents.CountAsync(a => a.TargetId != null && ids.Contains(a.TargetId.Value) && a.Action == "Application.Submitted", ct));
            var events = await verify.Set<ApplicationOutboxRecord>().AsNoTracking().Where(e => ids.Contains(e.ApplicationId)).ToListAsync(ct);
            Assert.Equal(users.Length, events.Count);
            Assert.All(events, e => { Assert.Equal("Application.Submitted", e.EventType); Assert.Null(e.ProcessedAt); });
            Assert.Equal(users.Length * 5, samples.Count);
            Assert.Equal(users.Length, samples.Count(s => s.Kind == "Created"));
            Assert.Equal(users.Length, samples.Count(s => s.Kind == "Replayed"));
            Assert.Equal(users.Length, samples.Count(s => s.Kind == "Conflict"));
            Assert.Equal(users.Length, samples.Count(s => s.Kind == "NotFound"));
            Assert.Equal(users.Length, samples.Count(s => s.Kind == "Read"));
            double P(double[] values, double p) => values[(int)Math.Ceiling(p * values.Length) - 1];
            var all = samples.Select(s => s.Milliseconds).Order().ToArray();
            output.WriteLine($"SUBMISSION_LOAD rounds={rounds} candidates={users.Length} concurrency={concurrency} requests={samples.Count} unexpected=0 elapsedMs={wall.Elapsed.TotalMilliseconds:F2} rps={samples.Count / wall.Elapsed.TotalSeconds:F2} p50Ms={P(all,.50):F2} p95Ms={P(all,.95):F2} p99Ms={P(all,.99):F2} maxMs={all[^1]:F2}");
            foreach (var group in samples.GroupBy(s => s.Kind).OrderBy(g => g.Key))
            {
                var values = group.Select(s => s.Milliseconds).Order().ToArray();
                output.WriteLine($"SUBMISSION_LOAD_KIND kind={group.Key} count={values.Length} p50Ms={P(values,.50):F2} p95Ms={P(values,.95):F2} p99Ms={P(values,.99):F2}");
            }
            Assert.True(P(all,.95) < 5000, "Synthetic mixed-write p95 exceeded the proposed 5s regression threshold.");
        }
        finally { Directory.Delete(directory, recursive: true); }
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
}
