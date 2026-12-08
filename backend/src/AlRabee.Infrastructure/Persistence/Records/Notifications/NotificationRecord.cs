namespace AlRabee.Infrastructure.Persistence.Records.Notifications;

public sealed class NotificationRecord
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public Guid? SourceEventId { get; set; }
    public Guid? ApplicationId { get; set; }
}
