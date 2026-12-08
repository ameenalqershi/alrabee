using AlRabee.Domain.Jobs;

namespace AlRabee.Application.Jobs;

public sealed record JobSnapshot(Guid Id, Guid OrganizationId, Guid StaffingRequestId, string Title, string Description,
    string City, string EmploymentType, string Status, long Revision, DateTimeOffset CreatedAt, DateTimeOffset? PublishedAt,
    DateTimeOffset? ExpiresAt, Guid CreatedByAdminId, Guid? PublishedByAdminId, string? Category = null, int? MinimumExperienceYears = null, string? WorkMode = null);
public sealed record JobHistoryItem(long Revision, Guid? ActorUserId, string Action, string? FromStatus, string ToStatus, string Reason, DateTimeOffset OccurredAt);
public enum JobOutcome { Saved, Forbidden, NotFound, Conflict, Invalid }
public sealed record JobResult(JobOutcome Outcome, JobSnapshot? Job = null);

public interface IStaffJobs
{
    Task<JobResult> CreateAsync(Guid actor, Guid session, Guid staffingId, JobDetails details, string reason, CancellationToken ct);
    Task<JobResult> EditAsync(Guid actor, Guid session, Guid id, long revision, JobDetails details, string reason, CancellationToken ct);
    Task<JobResult> ChangeAsync(Guid actor, Guid session, Guid id, long revision, JobCommand command, string reason, CancellationToken ct);
    Task<IReadOnlyList<JobSnapshot>?> ListAsync(Guid actor, Guid session, Guid? after, CancellationToken ct);
    Task<JobSnapshot?> ReadAsync(Guid actor, Guid session, Guid id, CancellationToken ct);
    Task<IReadOnlyList<JobHistoryItem>?> HistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct);
}
