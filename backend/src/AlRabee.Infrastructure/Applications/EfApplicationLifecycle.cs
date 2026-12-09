using AlRabee.Application.Applications;
using AlRabee.Domain.Applications;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Applications;

public sealed class EfApplicationLifecycle(AlRabeeDbContext db, TimeProvider clock) : IApplicationLifecycle
{
    // All reads/mutations revalidate identity and grants inside their transaction.
    private async Task<bool> Authorize(Guid actor, Guid session, bool candidate, CancellationToken ct)
    {
        if (candidate)
        {
            var users = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
            if (users.SingleOrDefault() is not { EmailConfirmed: true } ||
                !await db.PublicAccounts.AnyAsync(a => a.UserId == actor && !a.Suspended && !a.Erased && a.Kind == "Candidate", ct)) return false;
            var auth = (await db.PublicSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"PublicSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
            var now = clock.GetUtcNow();
            return auth is not null && auth.RevokedAt is null && auth.CreatedAt <= now && auth.AccessExpiresAt > now && auth.ExpiresAt > now;
        }
        var staff = (await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        var time = clock.GetUtcNow();
        return staff is { Enabled: true } && await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) &&
            !await db.PublicAccounts.AnyAsync(a => a.UserId == actor, ct) &&
            await db.StaffSessions.AnyAsync(s => s.Id == session && s.UserId == actor && s.RevokedAt == null && s.CreatedAt <= time && s.ExpiresAt > time, ct) &&
            await db.StaffPermissions.AnyAsync(p => p.UserId == actor && p.Permission == (int)StaffPermission.ManageApplications, ct);
    }

    public async Task<CandidateApplicationPage?> ListCandidateAsync(Guid actor, Guid session, string? status,
        DateTimeOffset? beforeCreatedAt, Guid? beforeId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 50 || (status is not null && !ApplicationLifecycle.IsStatus(status)) ||
            beforeCreatedAt.HasValue != beforeId.HasValue || beforeId == Guid.Empty)
            throw new ArgumentException("Invalid candidate application page.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorize(actor, session, true, ct)) return null;
        var applications = db.Applications.AsNoTracking().Where(a => a.CandidateId == actor);
        if (status != null) applications = applications.Where(a => a.Status == status);
        if (beforeCreatedAt is { } at && beforeId is { } id)
            applications = applications.Where(a => a.CreatedAt < at || (a.CreatedAt == at && a.Id.CompareTo(id) < 0));
        // Preserve historical application receipts even when the associated ad is no longer public.
        var visible = AlRabee.Infrastructure.Jobs.PublicJobVisibility.At(db, clock.GetUtcNow());
        var query = from a in applications
                    join j in visible on a.JobId equals j.Id into matches
                    from j in matches.DefaultIfEmpty()
                    orderby a.CreatedAt descending, a.Id descending
                    select new CandidateApplicationItem(a.Id, a.JobId, a.Status, a.Revision, a.CreatedAt, a.UpdatedAt,
                        j == null ? "Unavailable" : "Available", j == null ? null : j.Title);
        var rows = await query.Take(limit + 1).ToListAsync(ct);
        var more = rows.Count > limit;
        if (more) rows.RemoveAt(rows.Count - 1);
        await tx.CommitAsync(ct);
        return new(rows, more ? new(rows[^1].CreatedAt, rows[^1].Id) : null);
    }

    public async Task<LifecycleResult> ChangeAsync(Guid actor, Guid session, Guid id, long revision, ApplicationCommand command, string? reason, bool candidate, CancellationToken ct)
    {
        if (revision < 0 || revision == long.MaxValue || !Enum.IsDefined(command) ||
            (candidate ? command != ApplicationCommand.Withdraw || reason is not null : command == ApplicationCommand.Withdraw || !ApplicationLifecycle.ValidStaffReason(reason)))
            return new(LifecycleOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorize(actor, session, candidate, ct)) return new(LifecycleOutcome.Forbidden);
        // Lock only an owned record on candidate routes, avoiding cross-account disclosure.
        var rows = candidate
            ? await db.Applications.FromSqlInterpolated($"SELECT * FROM recruitment.\"Applications\" WHERE \"Id\" = {id} AND \"CandidateId\" = {actor} FOR UPDATE").ToListAsync(ct)
            : await db.Applications.FromSqlInterpolated($"SELECT * FROM recruitment.\"Applications\" WHERE \"Id\" = {id} FOR UPDATE").ToListAsync(ct);
        var app = rows.SingleOrDefault();
        if (app is null) return new(LifecycleOutcome.NotFound);
        if (!await Authorize(actor, session, candidate, ct)) return new(LifecycleOutcome.Forbidden);
        var next = ApplicationLifecycle.Next(app.Status, command, candidate);
        if (app.Revision != revision || next is null) return new(LifecycleOutcome.Conflict);
        var now = clock.GetUtcNow();
        if (now < app.UpdatedAt) return new(LifecycleOutcome.Conflict);
        var from = app.Status;
        app.Status = next;
        app.Revision++;
        app.UpdatedAt = now;
        if (next is "Accepted" or "Rejected" or "Withdrawn") await AlRabee.Infrastructure.Coordination.EfCoordination.CancelActiveAsync(db, app, actor, candidate, now, ct);
        db.StatusHistory.Add(new()
        {
            Id = Guid.NewGuid(),
            ApplicationId = id,
            ActorUserId = actor,
            FromStatus = from,
            ToStatus = next,
            OccurredAt = now,
            Revision = app.Revision,
            Reason = candidate ? null : reason!.Trim()
        });
        db.AuditEvents.Add(new AuditEventRecord
        {
            Id = Guid.NewGuid(),
            ActorUserId = actor,
            OrganizationId = app.OrganizationId,
            Action = "Application." + command,
            TargetId = id,
            OccurredAt = now
        });
        db.Set<ApplicationOutboxRecord>().Add(new() { Id = Guid.NewGuid(), ApplicationId = id, EventType = "Application." + next, OccurredAt = now });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(LifecycleOutcome.Saved, State(app));
    }

    public async Task<LifecycleResult> ReadAsync(Guid actor, Guid session, Guid id, bool candidate, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorize(actor, session, candidate, ct)) return new(LifecycleOutcome.Forbidden);
        var app = await db.Applications.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id && (!candidate || a.CandidateId == actor), ct);
        await tx.CommitAsync(ct);
        return app is null ? new(LifecycleOutcome.NotFound) : new(LifecycleOutcome.Saved, State(app));
    }

    public async Task<IReadOnlyList<CandidateApplicationHistory>?> CandidateHistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorize(actor, session, true, ct) ||
            !await db.Applications.AnyAsync(a => a.Id == id && a.CandidateId == actor, ct)) return null;
        var items = await History(id).Select(x => new CandidateApplicationHistory(x.FromStatus, x.ToStatus, x.OccurredAt, x.Revision)).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return items;
    }

    public async Task<IReadOnlyList<StaffApplicationHistory>?> StaffHistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorize(actor, session, false, ct) || !await db.Applications.AnyAsync(a => a.Id == id, ct)) return null;
        var items = await History(id).Select(x => new StaffApplicationHistory(x.ActorUserId, x.FromStatus, x.ToStatus, x.OccurredAt, x.Revision, x.Reason)).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return items;
    }
    private IQueryable<StatusHistoryRecord> History(Guid id) => db.StatusHistory.AsNoTracking().Where(h => h.ApplicationId == id)
        .OrderByDescending(h => h.OccurredAt).ThenByDescending(h => h.Revision ?? -1).ThenByDescending(h => h.Id).Take(100);
    private static ApplicationState State(ApplicationRecord a) => new(a.Id, a.JobId, a.Status, a.Revision, a.CreatedAt, a.UpdatedAt);
}
