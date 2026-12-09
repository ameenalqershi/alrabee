namespace AlRabee.Infrastructure.Persistence.Records.Moderation;

public sealed class JobReportRecord
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public Guid ReporterId { get; set; }
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "Submitted";
    public long Revision { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class ModerationDecisionRecord
{
    public Guid Id { get; set; }
    public Guid? ReportId { get; set; }
    public Guid? AccountUserId { get; set; }
    public Guid ActorId { get; set; }
    public string Action { get; set; } = "";
    public string Reason { get; set; } = "";
    public long Revision { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
