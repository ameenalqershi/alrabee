using AlRabee.Domain.Common;

namespace AlRabee.Application.Identity;

/// <summary>Application use case; caller must deliver the transient token securely. Not an HTTP DTO.</summary>
public sealed class RegistrationService(IRegistrationStore store, IPasswordCredentialService passwords, IEmailVerificationTokens tokens)
{
    public async Task<Result<RegistrationOutcome>> RegisterAsync(string? email, string? name, string? kind,
        string? password, CancellationToken cancellationToken = default)
    {
        var details = RegistrationRules.Validate(email, name, kind, password);
        if (details.IsFailure)
            return Result<RegistrationOutcome>.Failure(details.Error);
        var hash = passwords.Hash(password!);
        var token = tokens.Issue();
        var created = await store.TryCreateAsync(details.Value, hash, token.Digest,
            token.ExpiresAt.AddMinutes(-30), token.ExpiresAt, cancellationToken);
        return Result<RegistrationOutcome>.Success(new RegistrationOutcome(created ? token : null));
    }
}
