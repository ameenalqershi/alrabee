namespace AlRabee.Domain.Identity;

/// <summary>Session lifetime and state rules, independent of persistence and HTTP.</summary>
public static class SessionPolicy
{
    public static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan AbsoluteLifetime = TimeSpan.FromDays(30);

    public static bool IsActive(DateTimeOffset createdAt, DateTimeOffset expiresAt,
        DateTimeOffset? revokedAt, DateTimeOffset now) =>
        revokedAt is null && now >= createdAt && now < expiresAt;

    public static DateTimeOffset AccessExpiresAt(DateTimeOffset now, DateTimeOffset absoluteExpiry)
    {
        var expiry = now.Add(AccessLifetime);
        return expiry < absoluteExpiry ? expiry : absoluteExpiry;
    }
}
