namespace AlRabee.Application.Notifications;

public sealed record NotificationItem(Guid Id, string Type, string Body, Guid? ApplicationId, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);
public sealed record NotificationCursor(DateTimeOffset CreatedAt, Guid Id);
public sealed record NotificationPage(IReadOnlyList<NotificationItem> Items, NotificationCursor? Next, long UnreadCount);
public sealed record NotificationPreferences(bool ApplicationStatusUpdates);
public enum NotificationOutcome { Success, Forbidden, NotFound }
public interface IUserNotifications
{
    Task<NotificationPage?> ListAsync(Guid user, Guid session, bool unreadOnly, DateTimeOffset? before, Guid? beforeId, int limit, CancellationToken ct);
    Task<NotificationOutcome> MarkAsync(Guid user, Guid session, Guid id, bool read, CancellationToken ct);
    Task<NotificationPreferences?> PreferencesAsync(Guid user, Guid session, CancellationToken ct);
    Task<NotificationOutcome> SetPreferencesAsync(Guid user, Guid session, bool statusUpdates, CancellationToken ct);
}
