using AlRabee.Domain.Common;
using AlRabee.Domain.Jobs;

namespace AlRabee.Domain.Staffing;

public sealed record StaffingDetails
{
    private StaffingDetails(string title, int headcount, string city, string employmentType, string requirements, string? workMode)
    {
        Title = title; Headcount = headcount; City = city; EmploymentType = employmentType; Requirements = requirements; WorkMode = workMode;
    }

    public string Title { get; }
    public int Headcount { get; }
    public string City { get; }
    public string EmploymentType { get; }
    public string Requirements { get; }
    public string? WorkMode { get; }

    public static Result<StaffingDetails> Create(string? title, int headcount, string? city, string? employmentType, string? requirements, string? workMode = null)
    {
        if (!Valid(title, 200) || !(Valid(city, 120) || (workMode == "Remote" && city == "")) || !AlRabee.Domain.Jobs.WorkMode.IsOptional(workMode) || !Valid(requirements, 16000, true) ||
            headcount is < 1 or > 1000 ||
            employmentType is not ("FullTime" or "PartTime" or "Contract" or "Internship" or "Temporary"))
            return Result<StaffingDetails>.Failure(new Error("staffing.invalid", "Invalid staffing request details."));
        return Result<StaffingDetails>.Success(new StaffingDetails(title!.Trim(), headcount, city!.Trim(), employmentType, requirements!.Trim(), workMode));
    }

    private static bool Valid(string? value, int max, bool multiline = false) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= max &&
        !value.Any(c => (char.IsControl(c) && !(multiline && c is '\r' or '\n' or '\t')) ||
            char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
}
