using AlRabee.Application.Jobs;
using AlRabee.Domain.Jobs;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Jobs;

public sealed class EfPublicJobSearch(AlRabeeDbContext db, TimeProvider clock) : IPublicJobSearch
{
    public async Task<PublicJobPage> SearchAsync(JobSearchCriteria criteria, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var query = PublicJobVisibility.At(db, now);
        if (criteria.Query is { } term) query = query.Where(j => j.SearchText.Contains(term));
        if (criteria.Cities.Count > 0) { var cities = criteria.Cities.ToArray(); query = query.Where(j => cities.Contains(j.SearchCity)); }
        if (criteria.EmploymentTypes.Count > 0) { var types = criteria.EmploymentTypes.ToArray(); query = query.Where(j => types.Contains(j.EmploymentType)); }
        if (criteria.Categories.Count > 0) { var categories = criteria.Categories.ToArray(); query = query.Where(j => j.SearchCategory != null && categories.Contains(j.SearchCategory)); }
        if (criteria.WorkModes.Count > 0) { var modes = criteria.WorkModes.ToArray(); query = query.Where(j => j.WorkMode != null && modes.Contains(j.WorkMode)); }
        if (criteria.ExperienceYears is { } years) query = query.Where(j => j.MinimumExperienceYears != null && j.MinimumExperienceYears <= years);
        if (criteria.PublishedSince is { } since) query = query.Where(j => j.PublishedAt >= since);
        if (criteria.BeforePublishedAt is { } before && criteria.BeforeId is { } id)
            query = query.Where(j => j.PublishedAt < before || (j.PublishedAt == before && j.Id.CompareTo(id) < 0));
        var rows = await query.OrderByDescending(j => j.PublishedAt).ThenByDescending(j => j.Id)
            .Take(criteria.Limit + 1).Select(j => new PublicJobSummary(j.Id, j.Title, j.City, j.EmploymentType,
                j.PublishedAt!.Value, j.ExpiresAt, j.Category, j.MinimumExperienceYears, j.WorkMode)).ToListAsync(ct);
        var hasMore = rows.Count > criteria.Limit;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        return new(rows, hasMore ? new PublicJobCursor(rows[^1].PublishedAt, rows[^1].Id) : null);
    }
}
