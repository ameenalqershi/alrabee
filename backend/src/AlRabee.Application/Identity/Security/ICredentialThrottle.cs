namespace AlRabee.Application.Identity.Security;

public interface ICredentialThrottle
{
    /// <summary>Shared per-minute global and client budgets. Client identity is transport-derived.</summary>
    Task<bool> TryAcquireAsync(string scope, string clientKey, CancellationToken cancellationToken);
}
