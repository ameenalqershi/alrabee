using AlRabee.Domain.Applications;
namespace AlRabee.Application.Applications;

public enum SubmissionOutcome { Created, Replayed, Forbidden, NotFound, InvalidDocument, Conflict, Unavailable }
public sealed record SubmissionReceipt(Guid Id, Guid JobId, DateTimeOffset SubmittedAt);
public sealed record SubmissionResult(SubmissionOutcome Outcome, SubmissionReceipt? Receipt = null);

public interface ICandidateApplications
{
    Task<SubmissionResult> SubmitAsync(Guid candidate, Guid session, Guid jobId, ApplicationSubmission input, CancellationToken ct);
}
