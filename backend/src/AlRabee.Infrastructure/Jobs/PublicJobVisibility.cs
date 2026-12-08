using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Jobs;

/// <summary>One public visibility predicate for search and detail, evaluated in SQL at read time.</summary>
internal static class PublicJobVisibility
{
    internal static IQueryable<JobRecord> At(AlRabeeDbContext db, DateTimeOffset now) =>
        from job in db.Jobs.AsNoTracking()
        join origin in db.StaffingRequests.AsNoTracking()
            on new { job.StaffingRequestId, job.OrganizationId }
            equals new { StaffingRequestId = (Guid?)origin.Id, origin.OrganizationId }
        join organization in db.Organizations.AsNoTracking() on job.OrganizationId equals organization.Id
        where job.Status == "Published" && job.CreatedByAdminId != null &&
            job.PublishedByAdminId != null && job.PublishedAt != null && job.PublishedAt <= now &&
            (job.ExpiresAt == null || job.ExpiresAt > now) &&
            origin.Status == "Approved" && organization.Status == "Verified"
        select job;
}
