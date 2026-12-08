namespace AlRabee.Application.Identity;

public interface IRegistrationStore
{
    Task<bool> TryCreateAsync(RegistrationDetails details, string passwordHash, string digest,
        DateTimeOffset issuedAt, DateTimeOffset expiresAt, CancellationToken cancellationToken = default);

    Task<bool> TryConfirmAsync(string digest, DateTimeOffset now, CancellationToken cancellationToken = default);
}
