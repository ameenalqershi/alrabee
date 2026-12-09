using AlRabee.Domain.Notifications;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AlRabee.Infrastructure.Notifications;

public sealed class ApplicationNotificationDispatcher(AlRabeeDbContext db, TimeProvider clock, ILogger<ApplicationNotificationDispatcher> logger)
{
    // Transactional delivery: multiple replicas may poll, but only one owns a row.
    public async Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();
        var rows = await db.Set<ApplicationOutboxRecord>().FromSqlInterpolated($"""
            SELECT * FROM recruitment."ApplicationOutbox"
            WHERE "ProcessedAt" IS NULL AND "FailedAt" IS NULL AND "OccurredAt" <= {now} AND ("NextAttemptAt" IS NULL OR "NextAttemptAt" <= {now})
            ORDER BY "OccurredAt", "Id" LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);
        var item = rows.SingleOrDefault();
        if (item is null) return false;
        var id = item.Id;
        await tx.CreateSavepointAsync("delivery", ct);
        try
        {
            var owner = await db.Applications.Where(a => a.Id == item.ApplicationId).Select(a => a.CandidateId).SingleAsync(ct);
            await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {owner} FOR UPDATE").AsNoTracking().ToListAsync(ct);
            var message = NotificationPolicy.Message(item.EventType) ?? throw new InvalidOperationException("Unknown event.");
            var eligible = await db.PublicAccounts.AnyAsync(a => a.UserId == owner && !a.Erased && a.Kind == "Candidate", ct);
            var optedOut = await db.Set<NotificationPreferenceRecord>().AnyAsync(p => p.UserId == owner && !p.ApplicationStatusUpdates, ct);
            if (eligible && (item.EventType == "Application.Submitted" || !optedOut) &&
                !await db.Notifications.AnyAsync(n => n.SourceEventId == id, ct))
                db.Notifications.Add(new NotificationRecord
                {
                    Id = Guid.NewGuid(),
                    UserId = owner,
                    Type = item.EventType,
                    Body = message,
                    ApplicationId = item.ApplicationId,
                    SourceEventId = id,
                    CreatedAt = item.OccurredAt
                });
            item.ProcessedAt = now < item.OccurredAt ? item.OccurredAt : now;
            item.NextAttemptAt = null;
            await db.SaveChangesAsync(ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            await tx.RollbackToSavepointAsync("delivery", ct);
            db.ChangeTracker.Clear();
            var failed = await db.Set<ApplicationOutboxRecord>().SingleAsync(e => e.Id == id, ct);
            failed.Attempts++;
            if (failed.Attempts >= NotificationPolicy.MaximumAttempts)
            {
                failed.FailedAt = now < failed.OccurredAt ? failed.OccurredAt : now;
                failed.NextAttemptAt = null;
            }
            else failed.NextAttemptAt = now + NotificationPolicy.RetryDelay(failed.Attempts);
            await db.SaveChangesAsync(ct);
            logger.LogWarning("Application notification delivery failed; attempt {Attempt}; terminal {Terminal}.", failed.Attempts, failed.FailedAt != null);
        }
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return true;
    }
}
