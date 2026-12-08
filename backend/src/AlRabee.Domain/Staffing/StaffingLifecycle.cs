namespace AlRabee.Domain.Staffing;

public enum StaffingCommand
{
    BeginReview = 1, RequestInformation, Approve, Reject, Clarify, RequestCancellation, Cancel
}

public static class StaffingLifecycle
{
    public static string? Next(string current, StaffingCommand command, bool staff) => (current, command, staff) switch
    {
        ("Submitted", StaffingCommand.BeginReview, true) => "UnderReview",
        ("UnderReview", StaffingCommand.RequestInformation, true) => "NeedsInformation",
        ("UnderReview", StaffingCommand.Approve, true) => "Approved",
        ("UnderReview", StaffingCommand.Reject, true) => "Rejected",
        ("NeedsInformation", StaffingCommand.Clarify, false) => "Submitted",
        ("Submitted" or "UnderReview" or "NeedsInformation" or "Approved", StaffingCommand.RequestCancellation, false) => "CancellationRequested",
        ("CancellationRequested", StaffingCommand.Cancel, true) => "Cancelled",
        ("CancellationRequested", StaffingCommand.BeginReview, true) => "UnderReview",
        _ => null
    };

    public static bool ValidReason(string? reason) => !string.IsNullOrWhiteSpace(reason) && reason.Length <= 4000 &&
        !reason.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'));
}
