namespace AlRabee.Infrastructure.Persistence.Records.Staffing;

public sealed class StaffingSubmissionRecord
{
    public Guid ActorUserId { get; set; }
    public Guid OrganizationId { get; set; }
    public string Key { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public Guid StaffingRequestId { get; set; }
}
