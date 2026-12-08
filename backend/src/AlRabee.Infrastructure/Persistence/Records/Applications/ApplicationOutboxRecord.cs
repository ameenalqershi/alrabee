namespace AlRabee.Infrastructure.Persistence.Records.Applications;

public sealed class ApplicationOutboxRecord
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public string EventType { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public DateTimeOffset? FailedAt { get; set; }
}
