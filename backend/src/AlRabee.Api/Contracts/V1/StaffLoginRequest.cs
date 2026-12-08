namespace AlRabee.Api.Contracts.V1;

public sealed record StaffLoginRequest(string? Email, string? Password, string? Code)
{
    public override string ToString() => "StaffLoginRequest [redacted]";
}
