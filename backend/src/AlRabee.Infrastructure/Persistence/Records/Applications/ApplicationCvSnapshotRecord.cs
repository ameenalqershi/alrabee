namespace AlRabee.Infrastructure.Persistence.Records.Applications;

public sealed class ApplicationCvSnapshotRecord
{
    public Guid ApplicationId { get; set; }
    public string Digest { get; set; } = "";
    public string OriginalName { get; set; } = "";
    public long SizeBytes { get; set; }
    public string ConsentVersion { get; set; } = "";
    public DateTimeOffset ConsentedAt { get; set; }
}
