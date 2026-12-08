namespace AlRabee.Application.Identity.Sessions;

public interface ISessionStore
{
    Task<PublicLoginAccount?> FindAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task<SessionIdentity?> CreateAsync(Guid userId, string expectedPasswordHash, string? upgradedHash,
        string accessDigest, string refreshDigest, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SessionIdentity?> RotateAsync(string refreshDigest, string nextAccessDigest, string nextRefreshDigest,
        DateTimeOffset now, CancellationToken cancellationToken);
    Task<SessionIdentity?> AuthenticateAsync(string accessDigest, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> RevokeAsync(string accessDigest, DateTimeOffset now, CancellationToken cancellationToken);
}
