namespace AlRabee.Api.Contracts.V1;

public sealed record LoginRequest(string? Email, string? Password)
{
    public override string ToString() => "LoginRequest [redacted]";
}
