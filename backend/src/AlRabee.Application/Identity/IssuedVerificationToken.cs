namespace AlRabee.Application.Identity;

/// <summary>Transient delivery secret. Persist only Digest and ExpiresAt; do not log or serialize this object.</summary>
public sealed class IssuedVerificationToken(string secret, string digest, DateTimeOffset expiresAt)
{
    public string Secret { get; } = secret;
    public string Digest { get; } = digest;
    public DateTimeOffset ExpiresAt { get; } = expiresAt;
}
