namespace AlRabee.Api.Contracts.V1;

public sealed record CsrfResponse(string RequestToken)
{
    public override string ToString() => "CsrfResponse [redacted]";
}
