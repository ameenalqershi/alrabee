namespace AlRabee.Infrastructure.Persistence.Records.Staffing;

public sealed class StaffingEmployerActionRecord
{
    public Guid Id { get; set; }
    public Guid StaffingRequestId { get; set; }
    public Guid ActorUserId { get; set; }
    public long Revision { get; set; }
    public string FromStatus { get; set; } = "";
    public string ToStatus { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}
