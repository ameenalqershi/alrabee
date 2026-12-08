namespace AlRabee.Domain.Organizations;

public static class OrganizationReviewPolicy
{
    public static bool Allows(string current, string requested) => (current, requested) is
        ("Pending", "Verified") or ("Pending", "Suspended") or
        ("Verified", "Suspended") or ("Suspended", "Pending");

    public static bool ValidReason(string? reason) => !string.IsNullOrWhiteSpace(reason) &&
        reason.Length <= 1000 && !reason.Any(char.IsControl);
}
