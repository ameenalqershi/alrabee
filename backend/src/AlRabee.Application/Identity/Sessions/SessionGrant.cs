namespace AlRabee.Application.Identity.Sessions;

/// <summary>Internal transport result. Only explicit DTOs may expose the two issued secrets.</summary>
public sealed class SessionGrant(SessionIdentity identity, SessionSecrets secrets)
{
    public SessionIdentity Identity { get; } = identity;
    public SessionSecrets Secrets { get; } = secrets;
}
