namespace AlRabee.Application.Identity;

/// <summary>Internal resend use case. HTTP callers must return a uniform acknowledgement for all outcomes.</summary>
public sealed class ResendVerificationService(IRegistrationStore store, IEmailVerificationTokens tokens)
{
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(2);

    public async Task<VerificationDelivery?> ResendAsync(string? email, CancellationToken cancellationToken = default)
    {
        var address = PublicEmail.NormalizeInput(email);
        if (address is null)
            return null;

        var token = tokens.Issue();
        var recipient = await store.TryRotateAsync(address.ToUpperInvariant(), token.Digest,
            token.IssuedAt, token.ExpiresAt, token.IssuedAt.Subtract(MinimumInterval), cancellationToken);
        return recipient is null ? null : new VerificationDelivery(recipient, token);
    }
}
