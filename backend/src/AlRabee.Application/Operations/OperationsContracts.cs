namespace AlRabee.Application.Operations;

public sealed record AuditItem(Guid Id, Guid? ActorUserId, Guid? OrganizationId, string Action, Guid? TargetId, DateTimeOffset OccurredAt);
public sealed record AuditCursor(DateTimeOffset OccurredAt, Guid Id);
public sealed record AuditPage(IReadOnlyList<AuditItem> Items, AuditCursor? Next);
public sealed record AccountDecision(Guid ActorId, string Action, string Reason, long Revision, DateTimeOffset OccurredAt);
public sealed record WorkerStatus(string Name, DateTimeOffset? LastSuccess, DateTimeOffset? LeaseUntil, int ConsecutiveFailures);
public sealed record OperationsStatus(long PendingNotifications, long FailedNotifications, long ExpiredAdvertisements, IReadOnlyList<WorkerStatus> Workers);
public interface IOperationsQuery
{
    Task<AuditPage?> AuditAsync(Guid actor, Guid session, Guid? target, string? action, DateTimeOffset? before, Guid? beforeId, int limit, CancellationToken ct);
    Task<IReadOnlyList<AccountDecision>?> AccountHistoryAsync(Guid actor, Guid session, Guid user, CancellationToken ct);
    Task<OperationsStatus?> StatusAsync(Guid actor, Guid session, CancellationToken ct);
}
