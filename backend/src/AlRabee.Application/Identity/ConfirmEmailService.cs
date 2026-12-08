namespace AlRabee.Application.Identity;

/// <summary>Accepts the delivered secret, never a stored digest as an authentication credential.</summary>
public sealed class ConfirmEmailService(IRegistrationStore store, IEmailVerificationTokens tokens, TimeProvider clock)
{
    public async Task<bool> ConfirmAsync(string? secret, CancellationToken cancellationToken = default)
    {
        var digest = tokens.DigestOf(secret);
        return digest is not null && await store.TryConfirmAsync(digest, clock.GetUtcNow(), cancellationToken);
    }
}
