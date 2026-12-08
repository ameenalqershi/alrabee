using AlRabee.Application.Notifications;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Notifications;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Notifications;

public sealed class EfUserNotifications(AlRabeeDbContext db, TimeProvider clock) : IUserNotifications
{
    private async Task<bool> Authorized(Guid user, Guid session, CancellationToken ct)
    {
        var owner = (await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {user} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var auth = (await db.PublicSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"PublicSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {user} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var now = clock.GetUtcNow();
        return owner is { EmailConfirmed: true } && auth is not null && auth.RevokedAt == null && auth.CreatedAt <= now &&
            auth.AccessExpiresAt > now && auth.ExpiresAt > now &&
            await db.PublicAccounts.AnyAsync(a => a.UserId == user && !a.Suspended && (a.Kind == "Candidate" || a.Kind == "Employer"), ct);
    }

    public async Task<NotificationPage?> ListAsync(Guid user, Guid session, bool unreadOnly, DateTimeOffset? before, Guid? beforeId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 50 || before.HasValue != beforeId.HasValue || beforeId == Guid.Empty) return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(user, session, ct)) return null;
        var all = db.Notifications.AsNoTracking().Where(n => n.UserId == user);
        var unread = await all.LongCountAsync(n => n.ReadAt == null, ct);
        var q = unreadOnly ? all.Where(n => n.ReadAt == null) : all;
        if (before is { } date && beforeId is { } id)
            q = q.Where(n => n.CreatedAt < date || (n.CreatedAt == date && n.Id.CompareTo(id) < 0));
        var items = await q.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).Take(limit + 1)
            .Select(n => new NotificationItem(n.Id, n.Type, n.Body, n.ApplicationId, n.CreatedAt, n.ReadAt)).ToListAsync(ct);
        var more = items.Count > limit;
        if (more) items.RemoveAt(items.Count - 1);
        await tx.CommitAsync(ct);
        return new(items, more ? new(items[^1].CreatedAt, items[^1].Id) : null, unread);
    }

    public async Task<NotificationOutcome> MarkAsync(Guid user, Guid session, Guid id, bool read, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(user, session, ct)) return NotificationOutcome.Forbidden;
        var row = await db.Notifications.SingleOrDefaultAsync(n => n.Id == id && n.UserId == user, ct);
        if (row is null) return NotificationOutcome.NotFound;
        var now = clock.GetUtcNow();
        row.ReadAt = read ? row.ReadAt ?? (now < row.CreatedAt ? row.CreatedAt : now) : null;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NotificationOutcome.Success;
    }

    public async Task<NotificationPreferences?> PreferencesAsync(Guid user, Guid session, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(user, session, ct)) return null;
        var preference = await db.Set<NotificationPreferenceRecord>().AsNoTracking().SingleOrDefaultAsync(p => p.UserId == user, ct);
        await tx.CommitAsync(ct);
        return new(preference?.ApplicationStatusUpdates ?? true);
    }
    public async Task<NotificationOutcome> SetPreferencesAsync(Guid user, Guid session, bool statusUpdates, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(user, session, ct)) return NotificationOutcome.Forbidden;
        var row = await db.Set<NotificationPreferenceRecord>().SingleOrDefaultAsync(p => p.UserId == user, ct);
        if (row is null) db.Add(new NotificationPreferenceRecord { UserId = user, ApplicationStatusUpdates = statusUpdates });
        else row.ApplicationStatusUpdates = statusUpdates;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NotificationOutcome.Success;
    }
}
