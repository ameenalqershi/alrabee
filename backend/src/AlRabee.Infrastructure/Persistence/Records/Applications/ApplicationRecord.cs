namespace AlRabee.Infrastructure.Persistence.Records.Applications;

public sealed class ApplicationRecord
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid CandidateId { get; set; }
    public Guid DocumentId { get; set; }
    public string Status { get; set; } = string.Empty;
    public long Revision { get; set; }
    public string? CoverLetter { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
