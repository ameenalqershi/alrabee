using System.Diagnostics;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
namespace AlRabee.Infrastructure.Operations;

public sealed class ExpirationOptions
{
    public bool Enabled { get; init; }
    public int IntervalSeconds { get; init; } = 60;
    public int LeaseSeconds { get; init; } = 120;
    public int BatchSize { get; init; } = 50;
    public bool Valid() => IntervalSeconds is >= 5 and <= 3600 && LeaseSeconds is >= 30 and <= 600 && BatchSize is >= 1 and <= 100;
}
public sealed class ExpirationWorker(AlRabeeDbContext db, TimeProvider clock, IOptions<ExpirationOptions> options)
{
    public const string Name = "job-expiration";
    // Database time prevents cross-replica clock skew from claiming another worker's lease.
    public async Task<Guid?> AcquireAsync(CancellationToken ct)
    {
        var token = Guid.NewGuid(); var seconds = options.Value.LeaseSeconds;
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO recruitment."WorkerLeases" ("Name","Token","LeaseUntil","ConsecutiveFailures")
            VALUES ({Name},{token},clock_timestamp()+{seconds}*interval '1 second',0)
            ON CONFLICT ("Name") DO UPDATE SET "Token"=EXCLUDED."Token","LeaseUntil"=EXCLUDED."LeaseUntil"
            WHERE (recruitment."WorkerLeases"."LeaseUntil" IS NULL OR recruitment."WorkerLeases"."LeaseUntil"<=clock_timestamp())
            AND (recruitment."WorkerLeases"."RetryAt" IS NULL OR recruitment."WorkerLeases"."RetryAt"<=clock_timestamp())
            """, ct);
        return changed == 1 ? token : null;
    }
    public async Task<int?> ProcessAsync(Guid token, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Hold the lease row lock through commit. A stale token cannot perform any mutation.
        var lease = (await db.Set<WorkerLeaseRecord>().FromSqlInterpolated($"""
            SELECT * FROM recruitment."WorkerLeases" WHERE "Name"={Name} AND "Token"={token}
            AND "LeaseUntil">clock_timestamp() FOR UPDATE
            """).ToListAsync(ct)).SingleOrDefault();
        if (lease == null) return null;
        var now = clock.GetUtcNow(); var count = options.Value.BatchSize;
        var jobs = await db.Jobs.FromSqlInterpolated($"""
            SELECT * FROM recruitment."Jobs" WHERE "Status"='Published' AND "CreatedByAdminId" IS NOT NULL
            AND "StaffingRequestId" IS NOT NULL AND "PublishedByAdminId" IS NOT NULL AND "ExpiresAt"<={now}
            AND "Revision"<{long.MaxValue}
            ORDER BY "ExpiresAt","Id" LIMIT {count} FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);
        foreach (var j in jobs)
        {
            j.Status = "Closed"; j.Revision++;
            db.Set<JobHistoryRecord>().Add(new() { JobId = j.Id, Revision = j.Revision, ActorUserId = null, Action = "Expire", FromStatus = "Published", ToStatus = "Closed", Reason = "Publication expired.", OccurredAt = now });
            db.AuditEvents.Add(new() { Id = Guid.NewGuid(), ActorUserId = null, OrganizationId = j.OrganizationId, TargetId = j.Id, Action = "Job.Expire", OccurredAt = now });
        }
        lease.Token = null; lease.LeaseUntil = null; lease.LastSuccess = now; lease.RetryAt = null; lease.ConsecutiveFailures = 0;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); db.ChangeTracker.Clear(); return jobs.Count;
    }
    public async Task FailAsync(Guid token, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE recruitment."WorkerLeases" SET "Token"=NULL,"LeaseUntil"=NULL,
            "RetryAt"=clock_timestamp()+LEAST(300,5*power(2,LEAST("ConsecutiveFailures",6)))*interval '1 second',
            "ConsecutiveFailures"=LEAST(10,"ConsecutiveFailures"+1)
            WHERE "Name"={Name} AND "Token"={token}
            """, ct);
    }
    public async Task RunAsync(CancellationToken ct)
    {
        using var activity = OperationsTelemetry.Activities.StartActivity("worker.job-expiration");
        var start = Stopwatch.GetTimestamp(); var result = "busy"; var items = 0;
        Guid? token = null;
        try
        {
            token = await AcquireAsync(ct); if (token == null) return;
            var count = await ProcessAsync(token.Value, ct); result = count.HasValue ? "success" : "stale"; items = count ?? 0;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            result = "failure"; activity?.SetStatus(ActivityStatusCode.Error);
            if (token.HasValue) await FailAsync(token.Value, ct);
            throw;
        }
        finally { OperationsTelemetry.Record(Name, result, items, Stopwatch.GetElapsedTime(start).TotalMilliseconds); }
    }
}
internal sealed class ExpirationHostedWorker(IServiceScopeFactory scopes, IOptions<ExpirationOptions> options, TimeProvider clock, ILogger<ExpirationHostedWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!options.Value.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds), clock);
        do
        {
            try { await using var scope = scopes.CreateAsyncScope(); await scope.ServiceProvider.GetRequiredService<ExpirationWorker>().RunAsync(ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception) { log.LogWarning("Job expiration cycle failed."); }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
