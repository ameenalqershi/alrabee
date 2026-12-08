using AlRabee.Application.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AlRabee.Infrastructure.Identity;

/// <summary>Uses ASP.NET Core Identity's versioned, salted PBKDF2 format; never a custom password hash.</summary>
public sealed class IdentityPasswordCredentialService : IPasswordCredentialService
{
    private sealed class Subject { }
    private static readonly Subject User = new();
    private readonly PasswordHasher<Subject> _hasher = new(Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
        IterationCount = 210_000
    }));

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        return _hasher.HashPassword(User, password);
    }

    public CredentialVerification Verify(string password, string encodedHash)
    {
        if (string.IsNullOrEmpty(password) || password.Length > RegistrationRules.MaximumPasswordLength ||
            string.IsNullOrEmpty(encodedHash) || encodedHash.Length > 1024)
            return CredentialVerification.Invalid;
        try
        {
            return _hasher.VerifyHashedPassword(User, encodedHash, password) switch
            {
                PasswordVerificationResult.Success => CredentialVerification.Valid,
                PasswordVerificationResult.SuccessRehashNeeded => CredentialVerification.RequiresRehash,
                _ => CredentialVerification.Invalid
            };
        }
        catch (FormatException)
        {
            return CredentialVerification.Invalid;
        }
    }
}
