namespace AlRabee.Application.Identity.Sessions;

/// <summary>Singleton dummy hash to exercise the password verifier for unknown accounts.</summary>
public sealed class LoginTimingCredential(IPasswordCredentialService passwords)
{
    public string Hash { get; } = passwords.Hash(Guid.NewGuid().ToString("N"));
}
