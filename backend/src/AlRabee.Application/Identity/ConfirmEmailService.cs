namespace AlRabee.Application.Identity;

/// <summary>The mailbox owner selects the final credential; an unverified signup credential is never activated.</summary>
public sealed class ConfirmEmailService(IRegistrationStore store, IEmailVerificationTokens tokens,
    IPasswordCredentialService passwords, TimeProvider clock)
{
    public async Task<bool> ConfirmAsync(string? secret, string? password, CancellationToken cancellationToken = default)
    {
        var digest = tokens.DigestOf(secret);
        if (digest is null || !RegistrationRules.IsValidPassword(password))
            return false;

        var hash = passwords.Hash(password!);
        return await store.TryConfirmAsync(digest, hash, clock.GetUtcNow(), cancellationToken);
    }
}
