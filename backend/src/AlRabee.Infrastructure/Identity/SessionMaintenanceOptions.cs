namespace AlRabee.Infrastructure.Identity;

public sealed class SessionMaintenanceOptions
{
    public const string SectionName = "SessionMaintenance";
    public bool Enabled { get; init; }
    public int IntervalMinutes { get; init; } = 10;
    public bool IsValid() => IntervalMinutes is >= 1 and <= 60;
}
