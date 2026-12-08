namespace AlRabee.Infrastructure.Persistence.Records.Identity;

public sealed class StaffPermissionRecord
{
    public Guid UserId { get; set; }
    public int Permission { get; set; }
}
