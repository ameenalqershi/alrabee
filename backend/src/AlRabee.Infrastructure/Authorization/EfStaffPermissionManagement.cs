using AlRabee.Application.Authorization;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Authorization;

/// <summary>Transactional delegation; actor may delegate only grants they currently hold, never mutate self.</summary>
public sealed class EfStaffPermissionManagement(AlRabeeDbContext db, TimeProvider clock) : IStaffPermissionManagement
{
    public Task<bool> ReplaceAsync(Guid actorId, Guid sessionId, Guid targetId, IReadOnlyCollection<StaffPermission> permissions, CancellationToken ct) =>
        ChangeAsync(actorId, sessionId, targetId, permissions, false, ct);

    public Task<bool> DisableAsync(Guid actorId, Guid sessionId, Guid targetId, CancellationToken ct) =>
        ChangeAsync(actorId, sessionId, targetId, [], true, ct);

    private async Task<bool> ChangeAsync(Guid actorId, Guid sessionId, Guid targetId, IReadOnlyCollection<StaffPermission> permissions,
        bool disable, CancellationToken ct)
    {
        if (actorId == targetId || actorId == Guid.Empty || targetId == Guid.Empty || permissions.Any(x => !Enum.IsDefined(x))) return false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Lock both identities in stable order to serialize delegation/revocation with staff login.
        var locked = await db.StaffAccounts.FromSqlInterpolated(
            $"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" IN ({actorId},{targetId}) ORDER BY \"UserId\" FOR UPDATE").ToListAsync(ct);
        var actor = locked.SingleOrDefault(x => x.UserId == actorId);
        var target = locked.SingleOrDefault(x => x.UserId == targetId);
        if (actor is not { Enabled: true } || target is not { Enabled: true }) return false;
        // Serialize delegation with logout; retain stable two-account lock ordering.
        await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\" = {sessionId} AND \"UserId\" = {actorId} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        var now = clock.GetUtcNow();
        if (!await db.StaffSessions.AnyAsync(s => s.Id == sessionId && s.UserId == actorId && s.RevokedAt == null &&
                s.CreatedAt <= now && s.ExpiresAt > now, ct) ||
            !await db.Users.AnyAsync(u => u.Id == actorId && u.EmailConfirmed, ct) ||
            await db.PublicAccounts.AnyAsync(p => p.UserId == actorId || p.UserId == targetId, ct)) return false;
        var actorGrants = await db.StaffPermissions.Where(p => p.UserId == actorId).Select(p => p.Permission).ToListAsync(ct);
        var oldGrants = await db.StaffPermissions.Where(p => p.UserId == targetId).Select(p => p.Permission).ToListAsync(ct);
        if (!actorGrants.Contains((int)StaffPermission.ManageStaff) ||
            permissions.Any(p => !actorGrants.Contains((int)p)) ||
            oldGrants.Any(p => !actorGrants.Contains(p))) return false;
        if (disable) target.Enabled = false;
        else
        {
            await db.StaffPermissions.Where(p => p.UserId == targetId).ExecuteDeleteAsync(ct);
            db.StaffPermissions.AddRange(permissions.Distinct().Select(p => new StaffPermissionRecord { UserId = targetId, Permission = (int)p }));
        }
        await db.StaffSessions.Where(s => s.UserId == targetId && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, x => x.CreatedAt > now ? x.CreatedAt : now), ct);
        db.AuditEvents.Add(new AuditEventRecord
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorId,
            TargetId = targetId,
            Action = disable ? "Staff.Disabled" : "Staff.PermissionsReplaced",
            OccurredAt = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
