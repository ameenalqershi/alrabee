namespace AlRabee.Application.Moderation;

public enum ModerationOutcome { Saved, Replayed, Forbidden, NotFound, Conflict, Invalid, Quota }
public sealed record ReportReceipt(Guid Id, Guid JobId, string Status, DateTimeOffset CreatedAt);
public sealed record StaffReport(Guid Id, Guid JobId, Guid ReporterId, string Category, string Description, string Status, long Revision, DateTimeOffset CreatedAt);
public sealed record ReportPage(IReadOnlyList<StaffReport> Items, Guid? Next);
public sealed record ModerationDecision(Guid ActorId, string Action, string Reason, long Revision, DateTimeOffset OccurredAt);
public sealed record AccountState(Guid UserId, string Kind, bool Suspended, long Revision);
public sealed record ReportResult(ModerationOutcome Outcome, ReportReceipt? Receipt = null);
public sealed record AccountResult(ModerationOutcome Outcome, AccountState? Account = null);
public interface IPlatformModeration
{
    Task<ReportResult> SubmitAsync(Guid actor, Guid session, Guid job, Guid report, string? category, string? description, CancellationToken ct);
    Task<ReportReceipt?> ReadOwnAsync(Guid actor, Guid session, Guid report, CancellationToken ct);
    Task<ReportPage?> ListReportsAsync(Guid actor, Guid session, string? status, Guid? after, int limit, CancellationToken ct);
    Task<ReportResult> DecideAsync(Guid actor, Guid session, Guid report, long revision, string? command, string? reason, CancellationToken ct);
    Task<IReadOnlyList<ModerationDecision>?> ReportHistoryAsync(Guid actor, Guid session, Guid report, CancellationToken ct);
    Task<AccountState?> ReadAccountAsync(Guid actor, Guid session, Guid user, CancellationToken ct);
    Task<AccountResult> ChangeAccountAsync(Guid actor, Guid session, Guid user, long revision, bool suspended, string? reason, CancellationToken ct);
}
