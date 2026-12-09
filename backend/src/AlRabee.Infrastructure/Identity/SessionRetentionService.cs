using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Identity;

/// <summary>Explicit maintenance operation; retain consumed grants until the family has expired.</summary>
public sealed class SessionRetentionService(AlRabeeDbContext db)
{
    public async Task<int> PurgeExpiredAsync(DateTimeOffset cutoff, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Bounded batch; lock families before deleting their dependent grants.
        var families = await db.PublicSessions.FromSqlInterpolated(
            $"SELECT * FROM recruitment.\"PublicSessions\" WHERE \"ExpiresAt\" <= {cutoff} ORDER BY \"ExpiresAt\", \"Id\" LIMIT 500 FOR UPDATE SKIP LOCKED")
            .AsNoTracking().ToListAsync(ct);
        var ids = families.Select(x => x.Id).ToArray();
        await db.RefreshGrants.Where(x => ids.Contains(x.SessionId)).ExecuteDeleteAsync(ct);
        var count = await db.PublicSessions.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync(ct);
        await db.EmailVerifications.Where(x => x.ExpiresAt <= cutoff && x.PendingMail != null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PendingMail, (string?)null)
                .SetProperty(x => x.MailNextAttemptAt, (DateTimeOffset?)null).SetProperty(x => x.MailAttempts, 0), ct);
        await db.PasswordRecoveries.Where(x => x.ExpiresAt <= cutoff).ExecuteDeleteAsync(ct);
        await db.CredentialThrottles.Where(x => x.WindowStart < cutoff.AddMinutes(-5)).ExecuteDeleteAsync(ct);
        await db.StaffSessions.Where(x => x.ExpiresAt <= cutoff).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
        return count;
    }
}
