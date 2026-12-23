namespace AlRabee.Infrastructure.Persistence.Records.Organizations;

public sealed class OrganizationRecord
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public long Version { get; set; } = 1;
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? City { get; set; }
    public string? Website { get; set; }
    public string? Sector { get; set; }
    public string? Summary { get; set; }
    public bool PublicListing { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
