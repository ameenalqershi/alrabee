namespace AlRabee.Infrastructure.Persistence.Records.Identity;

public sealed class PublicSessionRecord
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string AccessDigest { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset AccessExpiresAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
