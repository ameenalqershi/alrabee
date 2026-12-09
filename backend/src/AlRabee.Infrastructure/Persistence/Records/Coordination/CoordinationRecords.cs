namespace AlRabee.Infrastructure.Persistence.Records.Coordination;

public sealed class StaffingMessageRecord
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public Guid ActorId { get; set; }
    public string SenderRole { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class InterviewRecord
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public int DurationMinutes { get; set; }
    public string TimeZone { get; set; } = "";
    public string Mode { get; set; } = "";
    public string Instructions { get; set; } = "";
    public string Status { get; set; } = "Invited";
    public long Revision { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class InterviewHistoryRecord
{
    public Guid InterviewId { get; set; }
    public long Revision { get; set; }
    public Guid ActorId { get; set; }
    public string ActorRole { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}
