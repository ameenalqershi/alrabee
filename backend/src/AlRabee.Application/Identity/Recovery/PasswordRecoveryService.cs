namespace AlRabee.Application.Identity.Recovery;

public sealed class PasswordRecoveryService(IPasswordRecoveryStore store, IEmailVerificationTokens tokens,
    IPasswordCredentialService passwords, IPasswordRecoverySender sender, TimeProvider clock)
{
    public async Task RequestAsync(string? email, CancellationToken cancellationToken = default)
    {
        var address = PublicEmail.NormalizeInput(email);
        if (address is null) return;
        var token = tokens.Issue();
        var recipient = await store.IssueAsync(address.ToUpperInvariant(), token, cancellationToken);
        if (recipient is not null)
            await sender.TrySendRecoveryAsync(recipient, token, cancellationToken);
    }

    public async Task<bool> CompleteAsync(string? secret, string? password, CancellationToken cancellationToken = default)
    {
        var digest = tokens.DigestOf(secret);
        if (digest is null || !RegistrationRules.IsValidPassword(password)) return false;
        return await store.CompleteAsync(digest, passwords.Hash(password!), clock.GetUtcNow(), cancellationToken);
    }
}
