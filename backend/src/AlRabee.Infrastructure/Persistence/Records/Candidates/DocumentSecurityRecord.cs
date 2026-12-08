namespace AlRabee.Infrastructure.Persistence.Records.Candidates;

public sealed class DocumentSecurityRecord
{
    public Guid DocumentId { get; set; }
    public string Digest { get; set; } = "";
    public string Status { get; set; } = "Quarantined";
    public DateTimeOffset? ScannedAt { get; set; }
    public DateTimeOffset? BytesErasedAt { get; set; }
}
