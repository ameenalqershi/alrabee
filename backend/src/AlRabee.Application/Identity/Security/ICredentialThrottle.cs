namespace AlRabee.Application.Identity.Security;

public interface ICredentialThrottle
{
    /// <summary>Shared per-minute global and client budgets. Client identity is transport-derived.</summary>
    /// <summary>Shared account-target budget; independent of client IP and account existence.</summary>
    Task<bool> TryAcquireAccountAsync(string purpose, string normalizedEmail, CancellationToken cancellationToken);

    Task<bool> TryAcquireAsync(string scope, string clientKey, CancellationToken cancellationToken);
}
