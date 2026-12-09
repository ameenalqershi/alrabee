using AlRabee.Application.Identity;
using Microsoft.AspNetCore.DataProtection;

namespace AlRabee.Infrastructure.Identity;

internal static class IdentityMailProtection
{
    private static IDataProtector For(IDataProtectionProvider provider, bool recovery, Guid userId, string digest) =>
        provider.CreateProtector("AlRabee.IdentityMail.v1", recovery ? "recovery" : "verification", userId.ToString("N"), digest);

    public static string Protect(IDataProtectionProvider provider, bool recovery, Guid userId, IssuedVerificationToken token) =>
        For(provider, recovery, userId, token.Digest).Protect(token.Secret);

    public static string Unprotect(IDataProtectionProvider provider, bool recovery, Guid userId, string digest, string ciphertext) =>
        For(provider, recovery, userId, digest).Unprotect(ciphertext);
}
