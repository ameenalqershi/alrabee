namespace AlRabee.Infrastructure.Persistence.Records.Candidates;

public sealed class ProfileRecord
{
    public Guid UserId { get; set; }
    public string? Headline { get; set; }
    public string? Summary { get; set; }
    public string? City { get; set; }
    public long Version { get; set; } = 1;
    public string DetailsJson { get; set; } = "{}";
    public DateTimeOffset CreatedAt { get; set; }
}
