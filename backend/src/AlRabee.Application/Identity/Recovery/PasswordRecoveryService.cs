namespace AlRabee.Application.Identity.Recovery;

public sealed class PasswordRecoveryService(IPasswordRecoveryStore store, IEmailVerificationTokens tokens,
    IPasswordCredentialService passwords, TimeProvider clock)
{
    public async Task<VerificationDelivery?> RequestAsync(string? email, CancellationToken cancellationToken = default)
    {
        var address = PublicEmail.NormalizeInput(email);
        if (address is null) return null;
        var token = tokens.Issue();
        var recipient = await store.IssueAsync(address.ToUpperInvariant(), token, cancellationToken);
        return recipient is null ? null : new VerificationDelivery(recipient, token);
    }

    public async Task<bool> CompleteAsync(string? secret, string? password, CancellationToken cancellationToken = default)
    {
        var digest = tokens.DigestOf(secret);
        if (digest is null || !RegistrationRules.IsValidPassword(password)) return false;
        return await store.CompleteAsync(digest, passwords.Hash(password!), clock.GetUtcNow(), cancellationToken);
    }
}
