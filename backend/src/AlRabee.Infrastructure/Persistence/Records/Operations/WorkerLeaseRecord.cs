namespace AlRabee.Infrastructure.Persistence.Records.Operations;

public sealed class WorkerLeaseRecord
{
    public string Name { get; set; } = "";
    public Guid? Token { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public DateTimeOffset? LastSuccess { get; set; }
    public DateTimeOffset? RetryAt { get; set; }
    public int ConsecutiveFailures { get; set; }
}
