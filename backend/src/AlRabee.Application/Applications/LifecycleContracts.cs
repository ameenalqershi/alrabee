using AlRabee.Domain.Applications;
namespace AlRabee.Application.Applications;

public enum LifecycleOutcome { Saved, Forbidden, NotFound, Conflict, Invalid }
public sealed record ApplicationState(Guid Id, Guid JobId, string Status, long Revision, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record CandidateApplicationHistory(string? FromStatus, string ToStatus, DateTimeOffset OccurredAt, long? Revision);
public sealed record StaffApplicationHistory(Guid ActorUserId, string? FromStatus, string ToStatus, DateTimeOffset OccurredAt, long? Revision, string? Reason);
public sealed record LifecycleResult(LifecycleOutcome Outcome, ApplicationState? State = null);

public interface IApplicationLifecycle
{
    Task<LifecycleResult> ChangeAsync(Guid actor, Guid session, Guid id, long revision, ApplicationCommand command, string? reason, bool candidate, CancellationToken ct);
    Task<LifecycleResult> ReadAsync(Guid actor, Guid session, Guid id, bool candidate, CancellationToken ct);
    Task<IReadOnlyList<CandidateApplicationHistory>?> CandidateHistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct);
    Task<IReadOnlyList<StaffApplicationHistory>?> StaffHistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct);
}
