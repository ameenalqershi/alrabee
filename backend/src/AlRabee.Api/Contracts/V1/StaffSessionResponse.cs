using AlRabee.Application.Authorization;

namespace AlRabee.Api.Contracts.V1;

public sealed record StaffSessionResponse(Guid UserId, Guid SessionId, DateTimeOffset ExpiresAt, string[] Permissions)
{
    public static StaffSessionResponse From(StaffIdentity identity) =>
        new(identity.UserId, identity.SessionId, identity.ExpiresAt, identity.Permissions.Select(x => x.ToString()).ToArray());
}

public sealed record StaffTokenResponse(string AccessToken, StaffSessionResponse Session)
{
    public override string ToString() => "StaffTokenResponse [redacted]";
}
