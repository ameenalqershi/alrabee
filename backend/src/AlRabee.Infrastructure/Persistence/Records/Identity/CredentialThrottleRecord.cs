namespace AlRabee.Infrastructure.Persistence.Records.Identity;

public sealed class CredentialThrottleRecord
{
    public string Scope { get; set; } = string.Empty;
    public string Bucket { get; set; } = string.Empty;
    public DateTimeOffset WindowStart { get; set; }
    public int Count { get; set; }
}
