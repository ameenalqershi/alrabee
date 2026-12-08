using System.Buffers.Binary;
using AlRabee.Domain.Authorization;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace AlRabee.Infrastructure.Authorization;

/// <summary>RFC 6238 SHA-1, 30-second steps, six digits; accepts at most one neighboring step.</summary>
public static class TotpVerifier
{
    public static string Generate(ReadOnlySpan<byte> seed, long step)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(step);
        if (seed.Length != 20) throw new ArgumentException("A 160-bit seed is required.", nameof(seed));
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(seed, counter);
        var offset = hash[^1] & 15;
        var number = BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(offset, 4)) & 0x7fffffff;
        return (number % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    public static long? Match(ReadOnlySpan<byte> seed, string? code, DateTimeOffset now, long? lastStep)
    {
        if (seed.Length != 20 || code is null || code.Length != 6 || code.Any(c => c is < '0' or > '9')) return null;
        var current = now.ToUnixTimeSeconds() / 30;
        long? matched = null;
        foreach (var step in new[] { current - 1, current, current + 1 })
        {
            if (step < 0) continue;
            var same = CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(code), Encoding.ASCII.GetBytes(Generate(seed, step)));
            if (same && StaffSessionPolicy.IsFresh(lastStep, step)) matched = step;
        }
        return matched;
    }
}
