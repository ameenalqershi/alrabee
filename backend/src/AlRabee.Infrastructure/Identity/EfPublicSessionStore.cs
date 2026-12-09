using AlRabee.Application.Identity.Sessions;
using AlRabee.Domain.Identity;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Identity;

/// <summary>Session-family serialization uses a PostgreSQL row lock. Each use case owns its scoped context.</summary>
public sealed class EfPublicSessionStore(AlRabeeDbContext db) : ISessionStore
{
    public Task<PublicLoginAccount?> FindAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        (from user in db.Users.AsNoTracking()
         join account in db.PublicAccounts.AsNoTracking() on user.Id equals account.UserId
         where user.NormalizedEmail == normalizedEmail && !account.Suspended
         select new PublicLoginAccount(user.Id, account.Kind, user.EmailConfirmed, user.PasswordHash))
        .SingleOrDefaultAsync(cancellationToken);

    public async Task<SessionIdentity?> CreateAsync(Guid userId, string expectedPasswordHash, string? upgradedHash,
        string accessDigest, string refreshDigest, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        // Lock credential row so a future reset can use the same serialization boundary.
        var users = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {userId} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);
        var user = users.SingleOrDefault();
        var kind = await PublicKind(userId, cancellationToken);
        if (user is null || !user.EmailConfirmed || user.PasswordHash != expectedPasswordHash || kind is null)
            return null;
        if (upgradedHash is not null)
            await db.Users.Where(x => x.Id == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.PasswordHash, upgradedHash), cancellationToken);
        var expiry = now.Add(SessionPolicy.AbsoluteLifetime);
        var session = new PublicSessionRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            AccessDigest = accessDigest,
            CreatedAt = now,
            ExpiresAt = expiry,
            AccessExpiresAt = SessionPolicy.AccessExpiresAt(now, expiry)
        };
        db.PublicSessions.Add(session);
        db.RefreshGrants.Add(new RefreshGrantRecord { Digest = refreshDigest, SessionId = session.Id, IssuedAt = now });
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return Identity(session, kind);
    }

    public async Task<SessionIdentity?> RotateAsync(string refreshDigest, string nextAccessDigest, string nextRefreshDigest,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var sessionId = await db.RefreshGrants.AsNoTracking().Where(x => x.Digest == refreshDigest)
            .Select(x => (Guid?)x.SessionId).SingleOrDefaultAsync(cancellationToken);
        if (sessionId is null) return null;
        var sessions = await db.PublicSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"PublicSessions\" WHERE \"Id\" = {sessionId.Value} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);
        var session = sessions.SingleOrDefault();
        if (session is null || !SessionPolicy.IsActive(session.CreatedAt, session.ExpiresAt, session.RevokedAt, now))
            return null;
        var grant = await db.RefreshGrants.AsNoTracking().SingleAsync(x => x.Digest == refreshDigest, cancellationToken);
        if (grant.ConsumedAt is not null)
        {
            // Replay invalidates the whole family, including the access token issued by a competing refresh.
            await db.PublicSessions.Where(x => x.Id == session.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return null;
        }
        if (now < grant.IssuedAt) return null;
        var kind = await PublicKind(session.UserId, cancellationToken);
        if (kind is null) return null;
        await db.RefreshGrants.Where(x => x.Digest == refreshDigest)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAt, now), cancellationToken);
        session.AccessDigest = nextAccessDigest;
        session.AccessExpiresAt = SessionPolicy.AccessExpiresAt(now, session.ExpiresAt);
        await db.PublicSessions.Where(x => x.Id == session.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AccessDigest, nextAccessDigest)
                .SetProperty(x => x.AccessExpiresAt, session.AccessExpiresAt), cancellationToken);
        db.RefreshGrants.Add(new RefreshGrantRecord { Digest = nextRefreshDigest, SessionId = session.Id, IssuedAt = now });
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return Identity(session, kind);
    }

    public Task<SessionIdentity?> AuthenticateAsync(string accessDigest, DateTimeOffset now, CancellationToken cancellationToken) =>
        (from session in db.PublicSessions.AsNoTracking()
         join user in db.Users.AsNoTracking() on session.UserId equals user.Id
         join account in db.PublicAccounts.AsNoTracking() on user.Id equals account.UserId
         where session.AccessDigest == accessDigest && session.RevokedAt == null && session.CreatedAt <= now
            && session.ExpiresAt > now && session.AccessExpiresAt > now && user.EmailConfirmed
            && !account.Suspended && (account.Kind == "Candidate" || account.Kind == "Employer")
         select new SessionIdentity(session.Id, user.Id, account.Kind, session.AccessExpiresAt, session.ExpiresAt))
        .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> RevokeAsync(string accessDigest, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.PublicSessions.Where(x => x.AccessDigest == accessDigest && x.RevokedAt == null
            && x.CreatedAt <= now && x.ExpiresAt > now && x.AccessExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), cancellationToken) == 1;

    private Task<string?> PublicKind(Guid userId, CancellationToken cancellationToken) =>
        (from account in db.PublicAccounts.AsNoTracking()
         join user in db.Users.AsNoTracking() on account.UserId equals user.Id
         where user.Id == userId && user.EmailConfirmed && !account.Suspended && (account.Kind == "Candidate" || account.Kind == "Employer")
         select account.Kind).SingleOrDefaultAsync(cancellationToken);

    private static SessionIdentity Identity(PublicSessionRecord session, string kind) =>
        new(session.Id, session.UserId, kind, session.AccessExpiresAt, session.ExpiresAt);
}
