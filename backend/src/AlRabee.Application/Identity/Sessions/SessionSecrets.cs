namespace AlRabee.Application.Identity.Sessions;

/// <summary>Transient credentials; never log or persist this object.</summary>
public sealed class SessionSecrets(string accessToken, string refreshToken, string accessDigest, string refreshDigest)
{
    public string AccessToken { get; } = accessToken;
    public string RefreshToken { get; } = refreshToken;
    public string AccessDigest { get; } = accessDigest;
    public string RefreshDigest { get; } = refreshDigest;
}
