namespace AlRabee.Infrastructure.Persistence.Records.Jobs;

public sealed class JobHistoryRecord
{
    public Guid JobId { get; set; }
    public long Revision { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}
