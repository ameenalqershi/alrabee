using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
namespace AlRabee.Infrastructure.Privacy;

public sealed class PrivacyRetentionOptions
{
    public bool Enabled { get; init; }
    public int UnlinkedDays { get; init; } = 365;
    public int OrphanGraceHours { get; init; } = 48;
    public int BatchSize { get; init; } = 25;
    public int OrphanScanLimit { get; init; } = 500;
    public int IntervalMinutes { get; init; } = 60;
    public bool Valid() => UnlinkedDays is >= 30 and <= 3650 && OrphanGraceHours is >= 24 and <= 720 && BatchSize is >= 1 and <= 100 && OrphanScanLimit is >= 1 and <= 5000 && IntervalMinutes is >= 1 and <= 1440;
}
public sealed class AttachmentRetention(AlRabeeDbContext db, CvStorage storage, IOptions<PrivacyRetentionOptions> options, TimeProvider clock, OrphanScanCursor cursor)
{
    public async Task<int> SweepAsync(CancellationToken ct)
    {
        var policy = options.Value;
        if (!policy.Valid()) throw new InvalidOperationException("Invalid retention policy.");
        var now = clock.GetUtcNow();
        var cutoff = now.AddDays(-policy.UnlinkedDays);
        var candidates = await (from s in db.Set<DocumentSecurityRecord>()
                                join d in db.Documents on s.DocumentId equals d.Id
                                where s.BytesErasedAt == null && (s.Status == "Deleted" || d.CreatedAt <= cutoff)
                                && !db.Applications.Any(a => a.DocumentId == d.Id)
                                orderby d.CreatedAt, d.Id
                                select new { d.Id, d.UserId }).Take(policy.BatchSize).ToListAsync(ct);
        int removed = 0;
        foreach (var item in candidates)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {item.UserId} FOR UPDATE").AsNoTracking().ToListAsync(ct);
            var row = await db.Set<DocumentSecurityRecord>().SingleOrDefaultAsync(s => s.DocumentId == item.Id && s.BytesErasedAt == null, ct);
            if (row == null || await db.Applications.AnyAsync(a => a.DocumentId == item.Id, ct)) continue;
            row.Status = "Deleted";
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            try { storage.Delete(item.Id); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { db.ChangeTracker.Clear(); continue; }
            await db.Set<DocumentSecurityRecord>().Where(s => s.DocumentId == item.Id && s.Status == "Deleted").ExecuteUpdateAsync(s => s.SetProperty(x => x.BytesErasedAt, now), ct);
            db.ChangeTracker.Clear(); removed++;
        }
        // Enumerate at most the configured number of entries outside the upload lock.
        // The per-process cursor advances across cycles; it is not a database snapshot.
        var ids = cursor.Take(storage, policy.OrphanScanLimit, ct);
        var orphanCutoff = now.AddHours(-policy.OrphanGraceHours);
        var old = ids.Where(id => storage.IsOldCanonicalFile(id, orphanCutoff)).ToArray();
        if (old.Length == 0) return removed;
        await using var orphanTx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(160016)", ct);
        var registered = (await db.Documents.Where(d => old.Contains(d.Id)).Select(d => d.Id).ToListAsync(ct)).ToHashSet();
        int orphanAttempts = 0;
        foreach (var id in old)
        {
            ct.ThrowIfCancellationRequested();
            if (registered.Contains(id) || !storage.IsOldCanonicalFile(id, orphanCutoff)) continue;
            orphanAttempts++;
            try { storage.Delete(id); removed++; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            if (orphanAttempts >= policy.BatchSize) break;
        }
        await orphanTx.CommitAsync(ct);
        return removed;
    }
}
internal sealed class PrivacyRetentionWorker(IServiceScopeFactory scopes, IOptions<PrivacyRetentionOptions> options, TimeProvider clock, ILogger<PrivacyRetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!options.Value.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.IntervalMinutes), clock);
        while (await timer.WaitForNextTickAsync(ct))
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            using var activity = AlRabee.Infrastructure.Operations.OperationsTelemetry.Activities.StartActivity("worker.attachment-retention");
            try { await using var scope = scopes.CreateAsyncScope(); var count = await scope.ServiceProvider.GetRequiredService<AttachmentRetention>().SweepAsync(ct); AlRabee.Infrastructure.Operations.OperationsTelemetry.Record("attachment-retention", "success", count, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception) { activity?.SetStatus(System.Diagnostics.ActivityStatusCode.Error); AlRabee.Infrastructure.Operations.OperationsTelemetry.Record("attachment-retention", "failure", 0, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds); logger.LogWarning("Private attachment retention cycle failed."); }
        }
    }
}
public static class PrivacyRegistration
{
    public static IServiceCollection AddPrivacy(this IServiceCollection services)
    {
        services.AddOptions<PrivacyRetentionOptions>().BindConfiguration("PrivacyRetention").Validate(o => o.Valid(), "Invalid retention policy.").ValidateOnStart();
        services.AddScoped<AlRabee.Application.Privacy.IPrivacyService, EfPrivacyService>();
        services.AddSingleton<OrphanScanCursor>();
        services.AddScoped<AttachmentRetention>();
        services.AddHostedService<PrivacyRetentionWorker>();
        return services;
    }
}
