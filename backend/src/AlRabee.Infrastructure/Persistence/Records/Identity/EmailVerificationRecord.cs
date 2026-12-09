namespace AlRabee.Infrastructure.Persistence.Records.Identity;

public sealed class EmailVerificationRecord
{
    public Guid UserId { get; set; }
    public string Digest { get; set; } = string.Empty;
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public string? PendingMail { get; set; }
    public DateTimeOffset? MailNextAttemptAt { get; set; }
    public int MailAttempts { get; set; }
}
