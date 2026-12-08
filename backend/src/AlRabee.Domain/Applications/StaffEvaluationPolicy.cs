namespace AlRabee.Domain.Applications;

public static class StaffEvaluationPolicy
{
    public static bool ValidNote(string? note) => !string.IsNullOrWhiteSpace(note) && note.Length <= 2000 &&
        !note.Any(c => (char.IsControl(c) && c is not ('\r' or '\n' or '\t')) ||
            char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
    public static bool CanEvaluate(string status) => status is "Review" or "Interview";
    public static bool ValidStatus(string? status) => status is null or "Submitted" or "Review" or "Interview" or "Accepted" or "Rejected" or "Withdrawn";
}
