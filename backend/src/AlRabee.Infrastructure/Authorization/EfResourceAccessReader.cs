using AlRabee.Application.Authorization;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Authorization;

/// <summary>Authoritative membership and ownership projections; no document content is loaded.</summary>
public sealed class EfResourceAccessReader(AlRabeeDbContext db) : IResourceAccessReader
{
    public async Task<ResourceAccess?> ReadStaffingAsync(Guid actorId, Guid requestId, CancellationToken ct)
    {
        var result = await (from r in db.StaffingRequests.AsNoTracking()
                            join o in db.Organizations.AsNoTracking() on r.OrganizationId equals o.Id
                            where r.Id == requestId
                            select new
                            {
                                r.SubmittedByUserId,
                                r.OrganizationId,
                                Member = o.Status != "Suspended" && db.Memberships.Any(m =>
                                    m.UserId == actorId && m.OrganizationId == r.OrganizationId)
                            }).SingleOrDefaultAsync(ct);
        return result is null ? null : new ResourceAccess(result.SubmittedByUserId, result.OrganizationId, result.Member);
    }

    public async Task<ResourceAccess?> ReadOrganizationAsync(Guid actorId, Guid organizationId, CancellationToken ct)
    {
        var result = await db.Organizations.AsNoTracking().Where(o => o.Id == organizationId)
            .Select(o => new
            {
                o.Id,
                Member = o.Status != "Suspended" && db.Memberships.Any(m =>
                m.UserId == actorId && m.OrganizationId == o.Id)
            }).SingleOrDefaultAsync(ct);
        return result is null ? null : new ResourceAccess(OrganizationId: result.Id, VerifiedOrganizationMembership: result.Member);
    }

    public async Task<ResourceAccess?> ReadApplicationAsync(Guid applicationId, CancellationToken ct)
    {
        var result = await db.Applications.AsNoTracking().Where(a => a.Id == applicationId)
            .Select(a => new { a.CandidateId, a.OrganizationId }).SingleOrDefaultAsync(ct);
        return result is null ? null : new ResourceAccess(result.CandidateId, result.OrganizationId);
    }

    public async Task<ResourceAccess?> ReadDocumentAsync(Guid documentId, CancellationToken ct)
    {
        var owner = await db.Documents.AsNoTracking().Where(d => d.Id == documentId)
            .Select(d => (Guid?)d.UserId).SingleOrDefaultAsync(ct);
        return owner is null ? null : new ResourceAccess(owner);
    }
}
