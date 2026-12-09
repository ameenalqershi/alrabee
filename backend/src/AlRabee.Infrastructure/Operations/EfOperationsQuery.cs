using AlRabee.Application.Operations;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Moderation;
using AlRabee.Infrastructure.Persistence.Records.Operations;
using Microsoft.EntityFrameworkCore;
namespace AlRabee.Infrastructure.Operations;

public sealed class EfOperationsQuery(AlRabeeDbContext db, TimeProvider clock) : IOperationsQuery
{
    private async Task<bool> Authorized(Guid actor, Guid session, bool accounts, CancellationToken ct)
    {
        await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\"={actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        // Serialize sensitive audit reads with concurrent session revocation.
        var auth = (await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\"={session} AND \"UserId\"={actor} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var now = clock.GetUtcNow();
        if (!await db.StaffAccounts.AnyAsync(a => a.UserId == actor && a.Enabled, ct) || !await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) ||
            await db.PublicAccounts.AnyAsync(a => a.UserId == actor, ct) || auth is null || auth.RevokedAt != null || auth.CreatedAt > now || auth.ExpiresAt <= now) return false;
        var grants = await db.StaffPermissions.Where(p => p.UserId == actor).Select(p => p.Permission).ToListAsync(ct);
        return grants.Contains((int)StaffPermission.ReadAudit) && (!accounts || grants.Contains((int)StaffPermission.ManageUsers));
    }
    public async Task<AuditPage?> AuditAsync(Guid actor, Guid session, Guid? target, string? action, DateTimeOffset? before, Guid? beforeId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100 || before.HasValue != beforeId.HasValue || beforeId == Guid.Empty || action?.Length > 128) return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(actor, session, false, ct)) return null;
        var q = db.AuditEvents.AsNoTracking();
        if (target.HasValue) q = q.Where(a => a.TargetId == target);
        if (action != null) q = q.Where(a => a.Action == action);
        // PostgreSQL row comparison turns the full cursor into a composite index bound.
        if (before is { } date && beforeId is { } id)
            q = q.Where(a => EF.Functions.LessThan(ValueTuple.Create(a.OccurredAt, a.Id), ValueTuple.Create(date, id)));
        var rows = await q.OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id).Take(limit + 1).Select(a => new AuditItem(a.Id, a.ActorUserId, a.OrganizationId, a.Action, a.TargetId, a.OccurredAt)).ToListAsync(ct);
        var more = rows.Count > limit; if (more) rows.RemoveAt(rows.Count - 1);
        db.AuditEvents.Add(new() { Id = Guid.NewGuid(), ActorUserId = actor, TargetId = null, Action = "Audit.Read", OccurredAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(rows, more ? new(rows[^1].OccurredAt, rows[^1].Id) : null);
    }
    public async Task<IReadOnlyList<AccountDecision>?> AccountHistoryAsync(Guid actor, Guid session, Guid user, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(actor, session, true, ct) || !await db.PublicAccounts.AnyAsync(a => a.UserId == user, ct)) return null;
        var rows = await db.Set<ModerationDecisionRecord>().AsNoTracking().Where(r => r.AccountUserId == user).OrderByDescending(r => r.Revision).Take(100)
            .Select(r => new AccountDecision(r.ActorId, r.Action, r.Reason, r.Revision, r.OccurredAt)).ToListAsync(ct);
        db.AuditEvents.Add(new() { Id = Guid.NewGuid(), ActorUserId = actor, TargetId = user, Action = "Audit.AccountHistoryRead", OccurredAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return rows;
    }
    public async Task<OperationsStatus?> StatusAsync(Guid actor, Guid session, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        try
        {
            if (!await Authorized(actor, session, false, ct)) return null;
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == Npgsql.PostgresErrorCodes.SerializationFailure)
        {
            return null;
        }
        catch (InvalidOperationException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.SerializationFailure })
        {
            // The Npgsql EF execution strategy wraps transient serialization failures.
            return null;
        }
        var events = db.Set<ApplicationOutboxRecord>().AsNoTracking(); var now = clock.GetUtcNow();
        var pending = await events.LongCountAsync(e => e.ProcessedAt == null && e.FailedAt == null, ct);
        var failed = await events.LongCountAsync(e => e.FailedAt != null, ct);
        var expired = await db.Jobs.LongCountAsync(j => j.Status == "Published" && j.CreatedByAdminId != null && j.StaffingRequestId != null && j.ExpiresAt <= now, ct);
        var workers = await db.Set<WorkerLeaseRecord>().AsNoTracking().OrderBy(w => w.Name).Select(w => new WorkerStatus(w.Name, w.LastSuccess, w.LeaseUntil, w.ConsecutiveFailures)).ToListAsync(ct);
        await tx.CommitAsync(ct); return new(pending, failed, expired, workers);
    }
}
