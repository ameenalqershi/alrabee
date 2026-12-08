namespace AlRabee.Application.Jobs;

public enum SavedJobOutcome { Success, Forbidden, NotFound }
public sealed record SavedJobItem(Guid JobId, DateTimeOffset SavedAt, string Availability, PublicJobSummary? Job);
public sealed record SavedJobCursor(DateTimeOffset SavedAt, Guid JobId);
public sealed record SavedJobPage(IReadOnlyList<SavedJobItem> Items, SavedJobCursor? Next);

public interface ISavedJobs
{
    Task<SavedJobPage?> ListAsync(Guid owner, DateTimeOffset? beforeSavedAt, Guid? beforeJobId, int limit, CancellationToken ct);
    Task<SavedJobOutcome> SaveAsync(Guid owner, Guid jobId, CancellationToken ct);
    Task<SavedJobOutcome> RemoveAsync(Guid owner, Guid jobId, CancellationToken ct);
}
