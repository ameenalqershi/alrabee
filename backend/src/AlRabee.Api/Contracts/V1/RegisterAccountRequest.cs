namespace AlRabee.Api.Contracts.V1;

public sealed record RegisterAccountRequest(string? Email, string? DisplayName, string? AccountKind, string? Password, string? PhoneNumber = null);
