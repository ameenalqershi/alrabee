namespace AlRabee.Infrastructure.Persistence.Records.Staffing;

public sealed class StaffingRequestRecord
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid SubmittedByUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int Headcount { get; set; }
    public string City { get; set; } = string.Empty;
    public string? WorkMode { get; set; }
    public string EmploymentType { get; set; } = string.Empty;
    public string Requirements { get; set; } = string.Empty;
    public string Status { get; set; } = "Submitted";
    public long Revision { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
