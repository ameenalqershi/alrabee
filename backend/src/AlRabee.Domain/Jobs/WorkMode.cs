namespace AlRabee.Domain.Jobs;

/// <summary>Null means unclassified, not an inferred work arrangement.</summary>
public static class WorkMode
{
    public static bool IsKnown(string? value) => value is "OnSite" or "Remote" or "Hybrid";
    public static bool IsOptional(string? value) => value is null || IsKnown(value);
}
