namespace AlRabee.Infrastructure.Persistence.Records.Identity;

public sealed class PublicAccountRecord
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Kind { get; set; } = string.Empty;
    public bool Suspended { get; set; }
    public bool Erased { get; set; }
    public long ModerationRevision { get; set; }
}
