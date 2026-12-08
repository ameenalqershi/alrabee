using AlRabee.Domain.Common;
using AlRabee.Domain.Staffing;

namespace AlRabee.Domain.Jobs;

public sealed record JobDetails
{
    private JobDetails(string title, string description, string city, string employmentType, DateTimeOffset? expiresAt)
    { Title = title; Description = description; City = city; EmploymentType = employmentType; ExpiresAt = expiresAt; }
    public string Title { get; }
    public string Description { get; }
    public string City { get; }
    public string EmploymentType { get; }
    public DateTimeOffset? ExpiresAt { get; }
    public static Result<JobDetails> Create(string? title, string? description, string? city, string? employmentType,
        DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        var validated = StaffingDetails.Create(title, 1, city, employmentType, description);
        if (validated.IsFailure || (expiresAt is { } expiry && (expiry <= now || expiry > now.AddYears(1))))
            return Result<JobDetails>.Failure(new Error("job.invalid", "Invalid job details or expiry."));
        var d = validated.Value;
        return Result<JobDetails>.Success(new JobDetails(d.Title, d.Requirements, d.City, d.EmploymentType, expiresAt?.ToUniversalTime()));
    }
}
