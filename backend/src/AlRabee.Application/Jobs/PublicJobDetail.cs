namespace AlRabee.Application.Jobs;

// This projection contains only content approved for the public advertisement.
public sealed record PublicJobDetail(Guid Id, string Title, string Description, string City, string EmploymentType,
    DateTimeOffset PublishedAt, DateTimeOffset? ExpiresAt, string? Category, int? MinimumExperienceYears, string? WorkMode = null);

public interface IPublicJobDetail
{
    Task<PublicJobDetail?> ReadAsync(Guid id, CancellationToken ct);
}
