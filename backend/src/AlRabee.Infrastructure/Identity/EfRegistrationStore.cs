using AlRabee.Application.Identity;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AlRabee.Infrastructure.Identity;

/// <summary>Scoped store. Never accepts or persists a plaintext password or verification secret.</summary>
public sealed class EfRegistrationStore(AlRabeeDbContext db) : IRegistrationStore
{
    public async Task<bool> TryCreateAsync(RegistrationDetails details, string passwordHash, string digest,
        DateTimeOffset issuedAt, DateTimeOffset expiresAt, CancellationToken cancellationToken = default)
    {
        if (details.Kind is not (PublicAccountKind.Candidate or PublicAccountKind.Employer))
            throw new ArgumentOutOfRangeException(nameof(details));
        var id = Guid.NewGuid();
        db.Users.Add(new UserRecord
        {
            Id = id, NormalizedEmail = details.NormalizedEmail, DisplayName = details.DisplayName,
            PasswordHash = passwordHash, EmailConfirmed = false, CreatedAt = issuedAt
        });
        db.PublicAccounts.Add(new PublicAccountRecord { UserId = id, Email = details.Email, Kind = details.Kind.ToString() });
        db.EmailVerifications.Add(new EmailVerificationRecord
        {
            UserId = id, Digest = digest, IssuedAt = issuedAt, ExpiresAt = expiresAt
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

    public async Task<bool> TryConfirmAsync(string digest, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        // PostgreSQL rechecks the predicate after waiting for a concurrent writer.
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var userId = await db.EmailVerifications.AsNoTracking()
            .Where(x => x.Digest == digest && x.ConsumedAt == null && x.IssuedAt <= now && x.ExpiresAt > now)
            .Select(x => (Guid?)x.UserId).SingleOrDefaultAsync(cancellationToken);
        if (userId is null)
            return false;
        var claimed = await db.EmailVerifications
            .Where(x => x.UserId == userId && x.Digest == digest && x.ConsumedAt == null && x.IssuedAt <= now && x.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAt, now), cancellationToken);
        if (claimed != 1)
            return false;
        var confirmed = await db.Users.Where(x => x.Id == userId && !x.EmailConfirmed)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailConfirmed, true), cancellationToken);
        if (confirmed != 1)
            return false;
        await tx.CommitAsync(cancellationToken);
        return true;
    }
}
