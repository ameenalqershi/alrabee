namespace AlRabee.Infrastructure.Persistence.Records.Organizations;

public sealed class MembershipRecord
{
    public Guid OrganizationId { get; set; }
    public Guid UserId { get; set; }
    public string Role { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
