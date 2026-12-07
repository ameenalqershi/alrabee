namespace AlRabee.Infrastructure.Persistence.Records.Candidates;

public sealed class DocumentRecord
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public string OriginalName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
