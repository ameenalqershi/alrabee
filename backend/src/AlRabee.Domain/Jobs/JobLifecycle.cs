using AlRabee.Domain.Authorization;

namespace AlRabee.Domain.Jobs;

public enum JobCommand { SubmitForPublication = 1, Publish, Reject, Close }

public static class JobLifecycle
{
    public static StaffPermission? RequiredPermission(JobCommand command) => command switch
    {
        JobCommand.SubmitForPublication => StaffPermission.PrepareJob,
        JobCommand.Publish or JobCommand.Reject => StaffPermission.PublishJob,
        JobCommand.Close => StaffPermission.CloseJob,
        _ => null
    };

    public static string? Next(string current, JobCommand command) => (current, command) switch
    {
        ("Draft", JobCommand.SubmitForPublication) => "Pending",
        ("Pending", JobCommand.Publish) => "Published",
        ("Pending", JobCommand.Reject) => "Rejected",
        ("Draft" or "Pending" or "Published", JobCommand.Close) => "Closed",
        _ => null
    };

    public static bool CanEdit(string status) => status is "Draft" or "Pending" or "Published";
    public static bool ValidReason(string? reason) => !string.IsNullOrWhiteSpace(reason) && reason.Length <= 1000 &&
        !reason.Any(char.IsControl);
}
