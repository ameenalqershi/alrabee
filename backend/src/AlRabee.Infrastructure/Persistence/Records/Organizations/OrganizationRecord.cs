namespace AlRabee.Infrastructure.Persistence.Records.Organizations;

public sealed class OrganizationRecord
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
