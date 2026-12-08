namespace AlRabee.Application.Identity.Sessions;

public sealed record SessionIdentity(Guid SessionId, Guid UserId, string Kind, DateTimeOffset AccessExpiresAt, DateTimeOffset ExpiresAt);
