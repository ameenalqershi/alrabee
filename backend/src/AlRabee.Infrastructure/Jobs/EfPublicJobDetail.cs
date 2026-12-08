using AlRabee.Application.Jobs;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Jobs;

public sealed class EfPublicJobDetail(AlRabeeDbContext db, TimeProvider clock) : IPublicJobDetail
{
    public Task<PublicJobDetail?> ReadAsync(Guid id, CancellationToken ct) =>
        PublicJobVisibility.At(db, clock.GetUtcNow()).Where(j => j.Id == id)
            .Select(j => new PublicJobDetail(j.Id, j.Title, j.Description, j.City, j.EmploymentType,
                j.PublishedAt!.Value, j.ExpiresAt, j.Category, j.MinimumExperienceYears, j.WorkMode))
            .SingleOrDefaultAsync(ct);
}
