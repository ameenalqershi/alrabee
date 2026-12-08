namespace AlRabee.Infrastructure.Persistence.Records.Jobs;

public sealed class JobRecord
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    // Null only for legacy records from before centralized recruitment.
    public Guid? StaffingRequestId { get; set; }
    public Guid? CreatedByAdminId { get; set; }
    public Guid? PublishedByAdminId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string SearchText { get; private set; } = string.Empty;
    public string SearchCity { get; private set; } = string.Empty;
    public string? Category { get; set; }
    public string? SearchCategory { get; private set; }
    public int? MinimumExperienceYears { get; set; }
    public string? WorkMode { get; set; }
    public string EmploymentType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public long Revision { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
}
