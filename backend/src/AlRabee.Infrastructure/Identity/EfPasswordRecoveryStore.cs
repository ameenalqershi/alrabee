using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Recovery;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Identity;

public sealed class EfPasswordRecoveryStore(AlRabeeDbContext db) : IPasswordRecoveryStore
{
    public async Task<string?> IssueAsync(string normalizedEmail, IssuedVerificationToken token, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var users = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"NormalizedEmail\" = {normalizedEmail} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);
        var user = users.SingleOrDefault();
        if (user is null || !user.EmailConfirmed || user.PasswordHash is null) return null;
        var account = await db.PublicAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == user.Id, cancellationToken);
        if (account is null || account.Kind is not ("Candidate" or "Employer")) return null;
        var existing = await db.PasswordRecoveries.SingleOrDefaultAsync(x => x.UserId == user.Id, cancellationToken);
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
        var claimed = await db.PasswordRecoveries.Where(x => x.UserId == id && x.Digest == digest &&
            x.ConsumedAt == null && x.IssuedAt <= now && x.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAt, now), cancellationToken);
        if (claimed != 1) return false;
        await db.Users.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PasswordHash, finalHash), cancellationToken);
        await db.PublicSessions.Where(x => x.UserId == id && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, x => x.CreatedAt > now ? x.CreatedAt : now), cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return true;
    }
}
