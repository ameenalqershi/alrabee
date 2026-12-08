namespace AlRabee.Infrastructure.Persistence.Records.Applications;

public sealed class StatusHistoryRecord
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Guid ActorUserId { get; set; }
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; set; }
    public long? Revision { get; set; }
    public string? Reason { get; set; }
}
