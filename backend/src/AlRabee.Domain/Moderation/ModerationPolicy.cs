namespace AlRabee.Domain.Moderation;

public static class ModerationPolicy
{
    public static bool ValidReason(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 2000 &&
        !value.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t') || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
    public static bool ValidCategory(string? category) => category is "Misleading" or "Fraud" or "Inappropriate" or "Other";
    public static bool ValidStatus(string? status) => status is null or "Submitted" or "Review" or "Resolved" or "Dismissed";
    public static string? Next(string status, string? command) => (status, command) switch
    {
        ("Submitted", "BeginReview") => "Review",
        ("Review", "Resolve") => "Resolved",
        ("Review", "Dismiss") => "Dismissed",
        _ => null
    };
}
