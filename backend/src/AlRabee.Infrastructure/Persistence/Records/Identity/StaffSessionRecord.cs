namespace AlRabee.Infrastructure.Persistence.Records.Identity;

public sealed class StaffSessionRecord
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Digest { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
