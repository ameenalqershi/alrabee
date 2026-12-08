namespace AlRabee.Domain.Applications;

public enum ApplicationCommand { BeginReview = 1, MarkInterview, Accept, Reject, Withdraw }

/// <summary>Only explicit transitions are allowed; terminal states cannot be reopened.</summary>
public static class ApplicationLifecycle
{
    public static bool IsStatus(string? status) => status is "Submitted" or "Review" or "Interview" or "Accepted" or "Rejected" or "Withdrawn";

    public static string? Next(string status, ApplicationCommand command, bool candidate)
    {
        if (candidate)
            return command == ApplicationCommand.Withdraw && status is ("Submitted" or "Review" or "Interview")
                ? "Withdrawn" : null;
        return (status, command) switch
        {
            ("Submitted", ApplicationCommand.BeginReview) => "Review",
            ("Review", ApplicationCommand.MarkInterview) => "Interview",
            ("Review" or "Interview", ApplicationCommand.Reject) => "Rejected",
            ("Interview", ApplicationCommand.Accept) => "Accepted",
            _ => null
        };
    }

    public static bool ValidStaffReason(string? reason) =>
        !string.IsNullOrWhiteSpace(reason) && reason.Length <= 1000 &&
        !reason.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
}
