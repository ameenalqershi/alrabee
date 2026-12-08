namespace AlRabee.Domain.Authorization;

public static class StaffSessionPolicy
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    public static bool IsFresh(long? lastStep, long step) => step >= 0 && (lastStep is null || step > lastStep);
}
