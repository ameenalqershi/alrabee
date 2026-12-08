using AlRabee.Application.Identity.Sessions;

namespace AlRabee.Api.Contracts.V1;

public sealed record SessionTokenResponse(string AccessToken, string RefreshToken, string TokenType, SessionResponse Session)
{
    public static SessionTokenResponse From(SessionGrant grant) =>
        new(grant.Secrets.AccessToken, grant.Secrets.RefreshToken, "Bearer", SessionResponse.From(grant.Identity));

    // Avoid accidental plaintext exposure through diagnostic ToString().
    public override string ToString() => "SessionTokenResponse [redacted]";
}
