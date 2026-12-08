namespace AlRabee.Application.Identity.Sessions;

public interface ISessionManagement
{
    Task<IReadOnlyList<SessionIdentity>> ListAsync(Guid userId, DateTimeOffset now, CancellationToken ct);
    Task<bool> RevokeAsync(Guid userId, Guid sessionId, DateTimeOffset now, CancellationToken ct);
    Task<int> RevokeAllAsync(Guid userId, DateTimeOffset now, CancellationToken ct);
}
