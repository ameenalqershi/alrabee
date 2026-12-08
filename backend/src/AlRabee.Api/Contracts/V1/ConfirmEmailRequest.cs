namespace AlRabee.Api.Contracts.V1;

public sealed record ConfirmEmailRequest(string? Token, string? Password);
