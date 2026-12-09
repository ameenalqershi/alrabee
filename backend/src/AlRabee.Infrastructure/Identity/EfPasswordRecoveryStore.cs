using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Recovery;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;

namespace AlRabee.Infrastructure.Identity;

public sealed class EfPasswordRecoveryStore(AlRabeeDbContext db, IDataProtectionProvider protection, TimeProvider clock) : IPasswordRecoveryStore
{
    public async Task<string?> IssueAsync(string normalizedEmail, IssuedVerificationToken token, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var users = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"NormalizedEmail\" = {normalizedEmail} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);
        var user = users.SingleOrDefault();
        if (user is null || !user.EmailConfirmed || user.PasswordHash is null) return null;
        var account = await db.PublicAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == user.Id, cancellationToken);
        if (account is null || account.Suspended || account.Kind is not ("Candidate" or "Employer")) return null;
        // Serialize with delivery before reading the tracked retry state. Otherwise a failed send
        // can increment MailAttempts between this read and SaveChanges, inheriting the old count.
        var existing = (await db.PasswordRecoveries.FromSqlInterpolated($"SELECT * FROM recruitment.\"PasswordRecoveries\" WHERE \"UserId\" = {user.Id} FOR UPDATE")
            .ToListAsync(cancellationToken)).SingleOrDefault();
        if (token.ExpiresAt <= clock.GetUtcNow()) return null;
        if (existing is not null && existing.IssuedAt > token.IssuedAt.AddMinutes(-2)) return null;
        if (existing is null)
        {
            existing = new PasswordRecoveryRecord { UserId = user.Id };
            db.PasswordRecoveries.Add(existing);
        }
        existing.Digest = token.Digest;
        existing.IssuedAt = token.IssuedAt;
        existing.ExpiresAt = token.ExpiresAt;
        existing.ConsumedAt = null;
        existing.PendingMail = IdentityMailProtection.Protect(protection, true, user.Id, token);
        existing.MailNextAttemptAt = token.IssuedAt;
        existing.MailAttempts = 0;
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return account.Email;
    }

    public async Task<bool> CompleteAsync(string digest, string finalHash, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var id = await db.PasswordRecoveries.AsNoTracking().Where(x => x.Digest == digest)
            .Select(x => (Guid?)x.UserId).SingleOrDefaultAsync(cancellationToken);
        if (id is null) return false;
        // Same credential-row lock as login. A stale verified password cannot create a session after reset.
        var users = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {id.Value} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);
        if (users.SingleOrDefault() is not { EmailConfirmed: true }) return false;
        _ = await db.PasswordRecoveries.FromSqlInterpolated($"SELECT * FROM recruitment.\"PasswordRecoveries\" WHERE \"UserId\" = {id.Value} FOR UPDATE").AsNoTracking().ToListAsync(cancellationToken);
        now = clock.GetUtcNow();
        var claimed = await db.PasswordRecoveries.Where(x => x.UserId == id && x.Digest == digest &&
            x.ConsumedAt == null && x.IssuedAt <= now && x.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAt, now)
                .SetProperty(x => x.PendingMail, (string?)null).SetProperty(x => x.MailNextAttemptAt, (DateTimeOffset?)null)
                .SetProperty(x => x.MailAttempts, 0), cancellationToken);
        if (claimed != 1) return false;
        await db.Users.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PasswordHash, finalHash), cancellationToken);
        await db.PublicSessions.Where(x => x.UserId == id && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, x => x.CreatedAt > now ? x.CreatedAt : now), cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return true;
    }
}
