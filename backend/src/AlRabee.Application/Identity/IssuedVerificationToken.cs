namespace AlRabee.Application.Identity;

/// <summary>Transient delivery secret. Persist digest and dates; delivery secret may be retained only in a purpose-bound encrypted pending mail payload. Do not log or serialize this object.</summary>
public sealed class IssuedVerificationToken(string secret, string digest, DateTimeOffset issuedAt, DateTimeOffset expiresAt)
{
    public string Secret { get; } = secret;
    public string Digest { get; } = digest;
    public DateTimeOffset IssuedAt { get; } = issuedAt;
    public DateTimeOffset ExpiresAt { get; } = expiresAt;
}
