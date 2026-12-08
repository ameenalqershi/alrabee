using AlRabee.Application.Identity.Sessions;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Identity;

public sealed class EfSessionManagement(AlRabeeDbContext db) : ISessionManagement
{
    public async Task<IReadOnlyList<SessionIdentity>> ListAsync(Guid userId, DateTimeOffset now, CancellationToken ct) =>
        await (from s in db.PublicSessions.AsNoTracking()
               join a in db.PublicAccounts.AsNoTracking() on s.UserId equals a.UserId
               where s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now
               orderby s.CreatedAt descending, s.Id
               select new SessionIdentity(s.Id, s.UserId, a.Kind, s.AccessExpiresAt, s.ExpiresAt)).Take(100).ToListAsync(ct);

    public async Task<bool> RevokeAsync(Guid userId, Guid sessionId, DateTimeOffset now, CancellationToken ct) =>
        await db.PublicSessions.Where(x => x.UserId == userId && x.Id == sessionId && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, x => x.CreatedAt > now ? x.CreatedAt : now), ct) == 1;

    public async Task<int> RevokeAllAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize against login so sessions created before this operation are revoked.
        _ = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {userId} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct);
        var count = await db.PublicSessions.Where(x => x.UserId == userId && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, x => x.CreatedAt > now ? x.CreatedAt : now), ct);
        await tx.CommitAsync(ct);
        return count;
    }
}
