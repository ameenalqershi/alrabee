using AlRabee.Application.Identity.Sessions;

namespace AlRabee.Api.Contracts.V1;

public sealed record SessionResponse(Guid SessionId, Guid UserId, string AccountKind,
    DateTimeOffset AccessExpiresAt, DateTimeOffset ExpiresAt)
{
    public static SessionResponse From(SessionIdentity identity) =>
        new(identity.SessionId, identity.UserId, identity.Kind, identity.AccessExpiresAt, identity.ExpiresAt);
}
