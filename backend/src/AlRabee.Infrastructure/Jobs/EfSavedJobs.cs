using AlRabee.Application.Jobs;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Jobs;

public sealed class EfSavedJobs(AlRabeeDbContext db, TimeProvider clock) : ISavedJobs
{
    private Task<bool> IsCandidate(Guid owner, CancellationToken ct) =>
        (from account in db.PublicAccounts.AsNoTracking()
         join user in db.Users.AsNoTracking() on account.UserId equals user.Id
         where account.UserId == owner && account.Kind == "Candidate" && !account.Suspended && user.EmailConfirmed
         select account).AnyAsync(ct);

    public async Task<SavedJobPage?> ListAsync(Guid owner, DateTimeOffset? beforeSavedAt, Guid? beforeJobId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 50 || beforeSavedAt.HasValue != beforeJobId.HasValue || beforeJobId == Guid.Empty)
            throw new ArgumentException("Invalid saved jobs page.");
        if (!await IsCandidate(owner, ct)) return null;
        var saved = db.SavedJobs.AsNoTracking().Where(s => s.UserId == owner);
        if (beforeSavedAt is { } at && beforeJobId is { } id)
            saved = saved.Where(s => s.CreatedAt < at || (s.CreatedAt == at && s.JobId.CompareTo(id) < 0));
        var eligible = PublicJobVisibility.At(db, clock.GetUtcNow());
        var query = from s in saved
                    join j in eligible on s.JobId equals j.Id into matches
                    from j in matches.DefaultIfEmpty()
                    orderby s.CreatedAt descending, s.JobId descending
                    select new SavedJobItem(s.JobId, s.CreatedAt, j == null ? "Unavailable" : "Available",
                        j == null ? null : new PublicJobSummary(j.Id, j.Title, j.City, j.EmploymentType,
                            j.PublishedAt!.Value, j.ExpiresAt, j.Category, j.MinimumExperienceYears, j.WorkMode));
        var rows = await query.Take(limit + 1).ToListAsync(ct);
        var more = rows.Count > limit;
        if (more) rows.RemoveAt(rows.Count - 1);
        return new(rows, more ? new SavedJobCursor(rows[^1].SavedAt, rows[^1].JobId) : null);
    }

    public async Task<SavedJobOutcome> SaveAsync(Guid owner, Guid jobId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockOwner(owner, ct);
        if (!await IsCandidate(owner, ct)) return SavedJobOutcome.Forbidden;
        // Retries for existing bookmarks succeed even if the advertisement is now unavailable.
        if (await db.SavedJobs.AnyAsync(s => s.UserId == owner && s.JobId == jobId, ct))
        {
            await tx.CommitAsync(ct);
            return SavedJobOutcome.Success;
        }
        if (!await PublicJobVisibility.At(db, clock.GetUtcNow()).AnyAsync(j => j.Id == jobId, ct))
            return SavedJobOutcome.NotFound;
        db.SavedJobs.Add(new SavedJobRecord { UserId = owner, JobId = jobId, CreatedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SavedJobOutcome.Success;
    }

    public async Task<SavedJobOutcome> RemoveAsync(Guid owner, Guid jobId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockOwner(owner, ct);
        if (!await IsCandidate(owner, ct)) return SavedJobOutcome.Forbidden;
        await db.SavedJobs.Where(s => s.UserId == owner && s.JobId == jobId).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
        return SavedJobOutcome.Success;
    }

    private async Task LockOwner(Guid owner, CancellationToken ct) =>
        _ = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {owner} FOR UPDATE").AsNoTracking().ToListAsync(ct);
}
