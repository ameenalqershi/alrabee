using AlRabee.Application.Candidates;
namespace AlRabee.Application.Applications;

public sealed record StaffCandidateItem(Guid ApplicationId, Guid CandidateId, string DisplayName, string? City, string Status, long Revision, DateTimeOffset SubmittedAt);
public sealed record StaffCandidateDetail(StaffCandidateItem Candidate, string? Headline, string? CoverLetter, bool HasConsentedCv);
public sealed record StaffCandidateCursor(DateTimeOffset SubmittedAt, Guid ApplicationId);
public sealed record StaffCandidatePage(IReadOnlyList<StaffCandidateItem> Items, StaffCandidateCursor? Next);
public sealed record StaffEvaluation(Guid Id, Guid ActorUserId, long ApplicationRevision, string Note, DateTimeOffset CreatedAt);
public enum EvaluationOutcome { Saved, Forbidden, NotFound, Conflict, Invalid }
public sealed record EvaluationResult(EvaluationOutcome Outcome, StaffEvaluation? Evaluation = null);
public interface IStaffCandidates
{
    Task<StaffCandidatePage?> ListAsync(Guid actor, Guid session, Guid job, string? status, DateTimeOffset? before, Guid? beforeId, int limit, CancellationToken ct);
    Task<StaffCandidateDetail?> ReadAsync(Guid actor, Guid session, Guid job, Guid application, CancellationToken ct);
    Task<CvDownload?> DownloadAsync(Guid actor, Guid session, Guid job, Guid application, CancellationToken ct);
    Task<EvaluationResult> EvaluateAsync(Guid actor, Guid session, Guid job, Guid application, Guid evaluationId, long revision, string? note, CancellationToken ct);
    Task<IReadOnlyList<StaffEvaluation>?> EvaluationsAsync(Guid actor, Guid session, Guid job, Guid application, CancellationToken ct);
}
