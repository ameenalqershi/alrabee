namespace AlRabee.Infrastructure.Persistence.Records.Notifications;

public sealed class NotificationPreferenceRecord
{
    public Guid UserId { get; set; }
    public bool ApplicationStatusUpdates { get; set; }
}
