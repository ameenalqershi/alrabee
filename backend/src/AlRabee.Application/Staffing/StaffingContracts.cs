using AlRabee.Domain.Staffing;

namespace AlRabee.Application.Staffing;

public sealed record StaffingSnapshot(Guid Id, Guid OrganizationId, string Title, int Headcount, string City,
    string EmploymentType, string Requirements, string Status, long Revision, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string? ClarificationMessage = null, string? WorkMode = null);
public sealed record StaffingHistoryItem(Guid ActorUserId, string ActorKind, string FromStatus, string ToStatus, string Reason, DateTimeOffset OccurredAt);
public enum StaffingOutcome { Saved, Replayed, Conflict, Forbidden, NotFound, Invalid, Quota }
public sealed record StaffingResult(StaffingOutcome Outcome, StaffingSnapshot? Request = null);

public interface IStaffingRequests
{
    Task<StaffingResult> SubmitAsync(Guid employer, Guid organization, string key, StaffingDetails details, CancellationToken ct);
    Task<IReadOnlyList<StaffingSnapshot>?> ListAsync(Guid actor, Guid? staffSession, Guid? organization, Guid? after, CancellationToken ct);
    Task<StaffingSnapshot?> ReadAsync(Guid actor, Guid? staffSession, Guid id, CancellationToken ct);
    Task<StaffingResult> ChangeAsync(Guid actor, Guid? staffSession, Guid id, long revision, StaffingCommand command,
        string reason, StaffingDetails? clarification, CancellationToken ct);
    Task<IReadOnlyList<StaffingHistoryItem>?> HistoryAsync(Guid actor, Guid staffSession, Guid id, CancellationToken ct);
}
