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
        // Never read from the administrative list; verify current publication and origin in one SQL query.
        var query = from job in db.Jobs.AsNoTracking()
                    join origin in db.StaffingRequests.AsNoTracking()
                        on new { job.StaffingRequestId, job.OrganizationId }
                        equals new { StaffingRequestId = (Guid?)origin.Id, origin.OrganizationId }
                    join organization in db.Organizations.AsNoTracking() on job.OrganizationId equals organization.Id
                    where job.Status == "Published" && job.CreatedByAdminId != null &&
                        job.PublishedByAdminId != null && job.PublishedAt != null && job.PublishedAt <= now &&
                        (job.ExpiresAt == null || job.ExpiresAt > now) &&
                        origin.Status == "Approved" && organization.Status == "Verified"
                    select job;
        if (criteria.Query is { } term) query = query.Where(j => j.SearchText.Contains(term));
        if (criteria.City is { } city) query = query.Where(j => j.SearchCity == city);
        if (criteria.EmploymentType is { } employment) query = query.Where(j => j.EmploymentType == employment);
        if (criteria.Category is { } category) query = query.Where(j => j.SearchCategory == category);
        if (criteria.ExperienceYears is { } years) query = query.Where(j => j.MinimumExperienceYears != null && j.MinimumExperienceYears <= years);
        if (criteria.PublishedSince is { } since) query = query.Where(j => j.PublishedAt >= since);
        if (criteria.BeforePublishedAt is { } before && criteria.BeforeId is { } id)
            query = query.Where(j => j.PublishedAt < before || (j.PublishedAt == before && j.Id.CompareTo(id) < 0));
        var rows = await query.OrderByDescending(j => j.PublishedAt).ThenByDescending(j => j.Id)
            .Take(criteria.Limit + 1).Select(j => new PublicJobSummary(j.Id, j.Title, j.City, j.EmploymentType,
                j.PublishedAt!.Value, j.ExpiresAt, j.Category, j.MinimumExperienceYears)).ToListAsync(ct);
        var hasMore = rows.Count > criteria.Limit;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        return new(rows, hasMore ? new PublicJobCursor(rows[^1].PublishedAt, rows[^1].Id) : null);
    }
}
