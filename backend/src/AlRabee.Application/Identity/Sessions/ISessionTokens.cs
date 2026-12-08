namespace AlRabee.Application.Identity.Sessions;

public interface ISessionTokens
{
    SessionSecrets Issue();
    string? DigestOf(string? token, SessionTokenKind kind);
}
