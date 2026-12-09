using AlRabee.Application.Identity;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using Npgsql;

namespace AlRabee.Infrastructure.Identity;

/// <summary>Scoped store. Never persists a plaintext password or verification secret; the pending delivery is encrypted.</summary>
public sealed class EfRegistrationStore(AlRabeeDbContext db, IDataProtectionProvider protection, TimeProvider clock) : IRegistrationStore
{
    public async Task<bool> TryCreateAsync(RegistrationDetails details, string passwordHash, IssuedVerificationToken token, CancellationToken cancellationToken = default)
    {
        if (details.Kind is not (PublicAccountKind.Candidate or PublicAccountKind.Employer))
            throw new ArgumentOutOfRangeException(nameof(details));
        var id = Guid.NewGuid();
        db.Users.Add(new UserRecord
        {
            Id = id,
            NormalizedEmail = details.NormalizedEmail,
            DisplayName = details.DisplayName,
            PasswordHash = passwordHash,
            EmailConfirmed = false,
            CreatedAt = token.IssuedAt
        });
        db.PublicAccounts.Add(new PublicAccountRecord { UserId = id, Email = details.Email, PhoneNumber = details.PhoneNumber, Kind = details.Kind.ToString() });
        db.EmailVerifications.Add(new EmailVerificationRecord
        {
            UserId = id,
            Digest = token.Digest,
            IssuedAt = token.IssuedAt,
            ExpiresAt = token.ExpiresAt,
            PendingMail = IdentityMailProtection.Protect(protection, false, id, token),
            MailNextAttemptAt = token.IssuedAt
        });
        try
        {
            // EF SaveChanges wraps the three inserts in one transaction.
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Users_NormalizedEmail" })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<string?> TryRotateAsync(string normalizedEmail, IssuedVerificationToken token, DateTimeOffset issuedBeforeOrAt, CancellationToken cancellationToken = default)
    {
        var target = await (from account in db.PublicAccounts.AsNoTracking()
                            join user in db.Users.AsNoTracking() on account.UserId equals user.Id
                            where user.NormalizedEmail == normalizedEmail && !user.EmailConfirmed && !account.Suspended
                            select new { account.UserId, account.Email }).SingleOrDefaultAsync(cancellationToken);
        if (target is null)
            return null;

        // The row predicate is re-evaluated by PostgreSQL after concurrent updates.
        // Confirmation and rotation contend for the same verification row.
        var ciphertext = IdentityMailProtection.Protect(protection, false, target.UserId, token);
        var changed = await db.EmailVerifications
            .Where(x => x.UserId == target.UserId && x.ConsumedAt == null && x.IssuedAt <= issuedBeforeOrAt)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Digest, token.Digest)
                .SetProperty(x => x.IssuedAt, token.IssuedAt)
                .SetProperty(x => x.ExpiresAt, token.ExpiresAt)
                .SetProperty(x => x.PendingMail, ciphertext)
                .SetProperty(x => x.MailNextAttemptAt, token.IssuedAt)
                .SetProperty(x => x.MailAttempts, 0), cancellationToken);
        return changed == 1 ? target.Email : null;
    }

    public async Task<bool> TryConfirmAsync(string digest, string finalPasswordHash, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        // PostgreSQL rechecks the predicate after waiting for a concurrent writer.
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var userId = await db.EmailVerifications.AsNoTracking()
            .Where(x => x.Digest == digest && x.ConsumedAt == null && x.IssuedAt <= now && x.ExpiresAt > now)
            .Select(x => (Guid?)x.UserId).SingleOrDefaultAsync(cancellationToken);
        if (userId is null)
            return false;
        // Lock in account-first order; mail worker may hold the token row during a bounded submission.
        _ = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {userId.Value} FOR UPDATE").AsNoTracking().ToListAsync(cancellationToken);
        _ = await db.EmailVerifications.FromSqlInterpolated($"SELECT * FROM recruitment.\"EmailVerifications\" WHERE \"UserId\" = {userId.Value} FOR UPDATE").AsNoTracking().ToListAsync(cancellationToken);
        now = clock.GetUtcNow();
        var claimed = await db.EmailVerifications
            .Where(x => x.UserId == userId && x.Digest == digest && x.ConsumedAt == null && x.IssuedAt <= now && x.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAt, now)
                .SetProperty(x => x.PendingMail, (string?)null).SetProperty(x => x.MailNextAttemptAt, (DateTimeOffset?)null)
                .SetProperty(x => x.MailAttempts, 0), cancellationToken);
        if (claimed != 1)
            return false;
        var confirmed = await db.Users.Where(x => x.Id == userId && !x.EmailConfirmed)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailConfirmed, true)
                .SetProperty(x => x.PasswordHash, finalPasswordHash), cancellationToken);
        if (confirmed != 1)
            return false;
        await tx.CommitAsync(cancellationToken);
        return true;
    }
}
