using System.Security.Cryptography;
using System.Text;

namespace AlRabee.Infrastructure.Authorization;

internal static class StaffToken
{
    public static string Issue() => "s_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static string? Digest(string? token)
    {
        if (token is null || token.Length != 66 || !token.StartsWith("s_", StringComparison.Ordinal) ||
            token.Skip(2).Any(c => c is not (>= '0' and <= '9') and not (>= 'A' and <= 'F'))) return null;
        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
    }
}
