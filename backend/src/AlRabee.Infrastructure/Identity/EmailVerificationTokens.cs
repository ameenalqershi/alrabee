using System.Security.Cryptography;
using AlRabee.Application.Identity;

namespace AlRabee.Infrastructure.Identity;

/// <summary>Cryptographic token primitives. Atomic one-time consumption must be enforced by the store.</summary>
public sealed class EmailVerificationTokens(TimeProvider clock) : IEmailVerificationTokens
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    private const int ByteCount = 32;
    private const int HexLength = ByteCount * 2;

    public IssuedVerificationToken Issue()
    {
        var bytes = RandomNumberGenerator.GetBytes(ByteCount);
        var now = clock.GetUtcNow();
        return new IssuedVerificationToken(Convert.ToHexString(bytes), Convert.ToHexString(SHA256.HashData(bytes)),
            now, now.Add(Lifetime));
    }

    public string? DigestOf(string? presentedSecret)
    {
        if (presentedSecret?.Length != HexLength)
            return null;
        try
        {
            return Convert.ToHexString(SHA256.HashData(Convert.FromHexString(presentedSecret)));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public bool Matches(string? presentedSecret, string? storedDigest, DateTimeOffset expiresAt)
    {
        if (clock.GetUtcNow() >= expiresAt || presentedSecret?.Length != HexLength || storedDigest?.Length != HexLength)
            return false;
        try
        {
            var expected = Convert.FromHexString(storedDigest);
            var actual = SHA256.HashData(Convert.FromHexString(presentedSecret));
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
