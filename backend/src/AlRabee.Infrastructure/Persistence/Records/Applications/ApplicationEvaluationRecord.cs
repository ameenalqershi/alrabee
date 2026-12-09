namespace AlRabee.Infrastructure.Persistence.Records.Applications;

public sealed class ApplicationEvaluationRecord
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Guid ActorUserId { get; set; }
    public long ApplicationRevision { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
