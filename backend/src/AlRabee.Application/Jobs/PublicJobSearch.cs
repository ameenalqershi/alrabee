using AlRabee.Domain.Jobs;

namespace AlRabee.Application.Jobs;

// Deliberate public projection: never expose organization contacts, origin or staff identifiers.
public sealed record PublicJobSummary(Guid Id, string Title, string City, string EmploymentType,
    DateTimeOffset PublishedAt, DateTimeOffset? ExpiresAt, string? Category = null, int? MinimumExperienceYears = null, string? WorkMode = null);
public sealed record PublicJobCursor(DateTimeOffset PublishedAt, Guid Id);
public sealed record PublicJobPage(IReadOnlyList<PublicJobSummary> Items, PublicJobCursor? Next);

public interface IPublicJobSearch
{
    Task<PublicJobPage> SearchAsync(JobSearchCriteria criteria, CancellationToken ct);
}
