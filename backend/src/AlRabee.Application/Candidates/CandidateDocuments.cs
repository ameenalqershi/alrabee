namespace AlRabee.Application.Candidates;

public enum CvScanOutcome { Clean, Infected, Unavailable }
public interface ICvScanner
{
    Task<CvScanOutcome> ScanAsync(ReadOnlyMemory<byte> content, CancellationToken ct);
}

public sealed record CvMetadata(Guid Id, string Name, long SizeBytes, string Status, DateTimeOffset CreatedAt);
public sealed record CvDownload(string Name, byte[] Content);
public enum CvWriteOutcome { Saved, Invalid, Forbidden, Quota, NotFound, InUse, Unavailable }
public sealed record CvWriteResult(CvWriteOutcome Outcome, CvMetadata? Document = null);
public interface ICandidateDocuments
{
    Task<IReadOnlyList<CvMetadata>?> ListAsync(Guid ownerId, CancellationToken ct);
    Task<CvWriteResult> UploadAsync(Guid ownerId, string name, byte[] content, CancellationToken ct);
    Task<CvWriteResult> ReplaceAsync(Guid ownerId, Guid previousId, string name, byte[] content, CancellationToken ct);
    Task<CvWriteResult> RescanAsync(Guid ownerId, Guid id, CancellationToken ct);
    Task<CvDownload?> DownloadAsync(Guid ownerId, Guid id, CancellationToken ct);
    Task<CvDownload?> DownloadStaffAsync(Guid actorId, Guid sessionId, Guid id, CancellationToken ct);
    Task<CvWriteOutcome> DeleteAsync(Guid ownerId, Guid id, CancellationToken ct);
}
