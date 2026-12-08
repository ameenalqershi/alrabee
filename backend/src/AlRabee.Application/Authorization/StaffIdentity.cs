using AlRabee.Domain.Authorization;

namespace AlRabee.Application.Authorization;

public sealed record StaffIdentity(Guid UserId, Guid SessionId, DateTimeOffset ExpiresAt, IReadOnlyList<StaffPermission> Permissions);
public sealed class StaffGrant(StaffIdentity identity, string accessToken)
{
    public StaffIdentity Identity { get; } = identity;
    public string AccessToken { get; } = accessToken;
}
