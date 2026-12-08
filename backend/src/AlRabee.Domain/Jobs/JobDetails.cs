using AlRabee.Domain.Common;
using AlRabee.Domain.Staffing;

namespace AlRabee.Domain.Jobs;

public sealed record JobDetails
{
    private JobDetails(string title, string description, string city, string employmentType, DateTimeOffset? expiresAt, string? category, int? minimumExperienceYears, string? workMode)
    { Title = title; Description = description; City = city; EmploymentType = employmentType; ExpiresAt = expiresAt; Category = category; MinimumExperienceYears = minimumExperienceYears; WorkMode = workMode; }
    public string Title { get; }
    public string Description { get; }
    public string City { get; }
    public string EmploymentType { get; }
    public DateTimeOffset? ExpiresAt { get; }
    public string? Category { get; }
    public int? MinimumExperienceYears { get; }
    public string? WorkMode { get; }
    public static Result<JobDetails> Create(string? title, string? description, string? city, string? employmentType,
        DateTimeOffset? expiresAt, DateTimeOffset now, string? category = null, int? minimumExperienceYears = null, string? workMode = null)
    {
        var validated = StaffingDetails.Create(title, 1, city, employmentType, description, workMode);
        if (validated.IsFailure || !ValidCategory(category) || minimumExperienceYears is < 0 or > 50 || (expiresAt is { } expiry && (expiry <= now || expiry > now.AddYears(1))))
            return Result<JobDetails>.Failure(new Error("job.invalid", "Invalid job details or expiry."));
        var d = validated.Value;
        return Result<JobDetails>.Success(new JobDetails(d.Title, d.Requirements, d.City, d.EmploymentType, expiresAt?.ToUniversalTime(), category?.Trim(), minimumExperienceYears, d.WorkMode));
    }
    private static bool ValidCategory(string? category) => category is null ||
        (!string.IsNullOrWhiteSpace(category) && category.Length <= 120 &&
         !category.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) &&
         JobSearchCriteria.Normalize(category.Trim()).Length > 0);
}
