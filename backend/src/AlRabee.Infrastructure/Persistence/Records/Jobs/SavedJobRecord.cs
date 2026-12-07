namespace AlRabee.Infrastructure.Persistence.Records.Jobs;

public sealed class SavedJobRecord
{
    public Guid UserId { get; set; }
    public Guid JobId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
