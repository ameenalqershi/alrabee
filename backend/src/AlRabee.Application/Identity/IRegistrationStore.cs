namespace AlRabee.Application.Identity;

public interface IRegistrationStore
{
    Task<bool> TryCreateAsync(RegistrationDetails details, string passwordHash, string digest,
        DateTimeOffset issuedAt, DateTimeOffset expiresAt, CancellationToken cancellationToken = default);

    // Return the registered delivery address only when a new digest was committed.
    Task<string?> TryRotateAsync(string normalizedEmail, string digest, DateTimeOffset issuedAt,
        DateTimeOffset expiresAt, DateTimeOffset issuedBeforeOrAt, CancellationToken cancellationToken = default);

    Task<bool> TryConfirmAsync(string digest, string finalPasswordHash, DateTimeOffset now, CancellationToken cancellationToken = default);
}
