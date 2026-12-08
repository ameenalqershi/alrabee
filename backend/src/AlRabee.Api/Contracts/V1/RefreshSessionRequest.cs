namespace AlRabee.Api.Contracts.V1;

public sealed record RefreshSessionRequest(string? RefreshToken)
{
    public override string ToString() => "RefreshSessionRequest [redacted]";
}
