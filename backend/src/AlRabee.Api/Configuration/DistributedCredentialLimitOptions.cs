namespace AlRabee.Api.Configuration;

public sealed class DistributedCredentialLimitOptions
{
    public const string SectionName = "DistributedCredentialLimits";
    public bool Enabled { get; init; }
}
