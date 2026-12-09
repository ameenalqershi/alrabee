namespace AlRabee.Application.Privacy;

public sealed record PrivacyReceipt(Guid Id, string Status, DateTimeOffset CreatedAt, long Revision);
public sealed record StaffPrivacyReceipt(Guid UserId, PrivacyReceipt Request);
public sealed record CvTicket(string Ticket, int ExpiresInSeconds);
public sealed record PrivacyDecisionResult(string Outcome, PrivacyReceipt? Receipt = null);
public sealed record DataExport(byte[] Content);
public interface IPrivacyService
{
    Task<DataExport?> ExportAsync(Guid actor, Guid session, CancellationToken ct);
    Task<PrivacyDecisionResult> RequestAsync(Guid actor, Guid session, Guid id, CancellationToken ct);
    Task<PrivacyReceipt?> ReadAsync(Guid actor, Guid session, Guid id, CancellationToken ct);
    Task<IReadOnlyList<StaffPrivacyReceipt>?> ListAsync(Guid actor, Guid session, CancellationToken ct);
    Task<PrivacyDecisionResult> DecideAsync(Guid actor, Guid session, Guid id, long revision, bool approve, string? reason, CancellationToken ct);
    Task<string?> IssueCvTicketAsync(Guid actor, Guid session, Guid document, CancellationToken ct);
    Task<AlRabee.Application.Candidates.CvDownload?> RedeemCvTicketAsync(Guid actor, Guid session, string ticket, CancellationToken ct);
}
