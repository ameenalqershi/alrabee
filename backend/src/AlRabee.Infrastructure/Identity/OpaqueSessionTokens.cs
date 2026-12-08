using System.Security.Cryptography;
using System.Text;
using AlRabee.Application.Identity.Sessions;

namespace AlRabee.Infrastructure.Identity;

public sealed class OpaqueSessionTokens : ISessionTokens
{
    public SessionSecrets Issue()
    {
        var access = "a_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var refresh = "r_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        return new SessionSecrets(access, refresh, DigestOf(access, SessionTokenKind.Access)!, DigestOf(refresh, SessionTokenKind.Refresh)!);
    }

    public string? DigestOf(string? token, SessionTokenKind kind)
    {
        var prefix = kind switch { SessionTokenKind.Access => "a_", SessionTokenKind.Refresh => "r_", _ => null };
        if (prefix is null || token is null || token.Length != 66 || !token.StartsWith(prefix, StringComparison.Ordinal))
            return null;
        foreach (var c in token.AsSpan(2))
            if (c is not (>= '0' and <= '9') and not (>= 'A' and <= 'F'))
                return null;
        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
    }
}
