namespace AlRabee.Infrastructure.Persistence.Records.Audit;

public sealed class AuditEventRecord
{
    public Guid Id { get; set; }
    public Guid? ActorUserId { get; set; }
    public Guid? OrganizationId { get; set; }
    public string Action { get; set; } = string.Empty;
    public Guid? TargetId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
