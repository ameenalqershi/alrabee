namespace AlRabee.Infrastructure.Persistence.Records.Staffing;

/// <summary>Administrative decision history; actor authorization is enforced by the application.</summary>
public sealed class StaffingDecisionRecord
{
    public Guid Id { get; set; }
    public Guid StaffingRequestId { get; set; }
    public Guid AdminUserId { get; set; }
    public string FromStatus { get; set; } = string.Empty;
    public string ToStatus { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; set; }
}
