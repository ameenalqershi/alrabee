namespace AlRabee.Infrastructure.Persistence.Records.Identity;

public sealed class RefreshGrantRecord
{
    public string Digest { get; set; } = string.Empty;
    public Guid SessionId { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}
