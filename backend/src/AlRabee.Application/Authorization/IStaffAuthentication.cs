namespace AlRabee.Application.Authorization;

public interface IStaffAuthentication
{
    Task<StaffGrant?> LoginAsync(string? email, string? password, string? code, CancellationToken ct = default);
    Task<StaffIdentity?> AuthenticateAsync(string? token, CancellationToken ct = default);
    Task<bool> LogoutAsync(string? token, CancellationToken ct = default);
}
