namespace AlRabee.Application.Coordination;

public enum CoordinationOutcome { Saved, Replayed, Forbidden, NotFound, Conflict, Invalid, Quota }
public sealed record StaffingMessage(Guid Id, Guid RequestId, string SenderRole, string Body, DateTimeOffset CreatedAt);
public sealed record MessagePage(IReadOnlyList<StaffingMessage> Items, Guid? Next);
public sealed record InterviewItem(Guid Id, Guid ApplicationId, DateTimeOffset StartsAt, int DurationMinutes, string TimeZone, string Mode, string Instructions, string Status, long Revision, DateTimeOffset CreatedAt);
public sealed record InterviewHistory(long Revision, string Status, string ActorRole, DateTimeOffset OccurredAt);
public sealed record InterviewInput(Guid Id, DateTimeOffset StartsAt, int DurationMinutes, string? TimeZone, string? Mode, string? Instructions);
public sealed record CoordinationResult<T>(CoordinationOutcome Outcome, T? Item = null) where T : class;
public interface ICoordination
{
    Task<MessagePage?> MessagesAsync(Guid actor, Guid session, Guid request, bool staff, Guid? after, int limit, CancellationToken ct);
    Task<CoordinationResult<StaffingMessage>> SendAsync(Guid actor, Guid session, Guid request, bool staff, Guid id, string? body, CancellationToken ct);
    Task<IReadOnlyList<InterviewItem>?> InterviewsAsync(Guid actor, Guid session, Guid application, bool staff, CancellationToken ct);
    Task<CoordinationResult<InterviewItem>> InviteAsync(Guid actor, Guid session, Guid application, InterviewInput input, CancellationToken ct);
    Task<CoordinationResult<InterviewItem>> ChangeAsync(Guid actor, Guid session, Guid application, Guid id, bool staff, long revision, string? command, CancellationToken ct);
    Task<IReadOnlyList<InterviewHistory>?> HistoryAsync(Guid actor, Guid session, Guid application, Guid id, bool staff, CancellationToken ct);
    Task<MessagePage?> IncomingAsync(Guid actor, Guid session, Guid? after, int limit, CancellationToken ct);
    Task<IReadOnlyList<InterviewItem>?> InterviewQueueAsync(Guid actor, Guid session, string? status, Guid? after, CancellationToken ct);
}
