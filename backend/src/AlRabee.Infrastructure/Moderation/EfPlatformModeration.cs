using AlRabee.Application.Moderation;
using AlRabee.Domain.Moderation;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Jobs;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Moderation;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
namespace AlRabee.Infrastructure.Moderation;

public sealed class EfPlatformModeration(AlRabeeDbContext db, TimeProvider clock) : IPlatformModeration
{
    private async Task<bool> Public(Guid actor, Guid session, CancellationToken ct)
    {
        var owner = (await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var auth = (await db.PublicSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"PublicSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var now = clock.GetUtcNow();
        return owner is { EmailConfirmed: true } && auth is not null && auth.RevokedAt == null && auth.CreatedAt <= now && auth.AccessExpiresAt > now && auth.ExpiresAt > now &&
            await db.PublicAccounts.AnyAsync(a => a.UserId == actor && !a.Suspended && (a.Kind == "Candidate" || a.Kind == "Employer"), ct);
    }
    private async Task<bool> Staff(Guid actor, Guid session, StaffPermission permission, CancellationToken ct)
    {
        var staff = (await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var auth = (await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var now = clock.GetUtcNow();
        return staff is { Enabled: true } && auth is not null && auth.RevokedAt == null && auth.CreatedAt <= now && auth.ExpiresAt > now &&
            await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) && !await db.PublicAccounts.AnyAsync(p => p.UserId == actor, ct) &&
            await db.StaffPermissions.AnyAsync(p => p.UserId == actor && p.Permission == (int)permission, ct);
    }
    public async Task<ReportResult> SubmitAsync(Guid actor, Guid session, Guid job, Guid report, string? category, string? description, CancellationToken ct)
    {
        if (job == Guid.Empty || report == Guid.Empty || !ModerationPolicy.ValidCategory(category) || !ModerationPolicy.ValidReason(description)) return new(ModerationOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Public(actor, session, ct)) return new(ModerationOutcome.Forbidden);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({report.ToString("D")}, 0))", ct);
        var prior = await db.Set<JobReportRecord>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == report, ct);
        if (prior != null)
            return prior.ReporterId == actor && prior.JobId == job && prior.Category == category && prior.Description == description!.Trim()
                ? new(ModerationOutcome.Replayed, Receipt(prior)) : new(ModerationOutcome.Conflict);
        var now = clock.GetUtcNow();
        if (!await PublicJobVisibility.At(db, now).AnyAsync(j => j.Id == job, ct)) return new(ModerationOutcome.NotFound);
        if (await db.Set<JobReportRecord>().AnyAsync(r => r.ReporterId == actor && r.JobId == job && (r.Status == "Submitted" || r.Status == "Review"), ct))
            return new(ModerationOutcome.Conflict);
        if (await db.Set<JobReportRecord>().CountAsync(r => r.ReporterId == actor && r.CreatedAt >= now.AddDays(-1), ct) >= 10)
            return new(ModerationOutcome.Quota);
        var row = new JobReportRecord { Id = report, JobId = job, ReporterId = actor, Category = category!, Description = description!.Trim(), CreatedAt = now };
        db.Add(row); Audit(actor, report, "Report.Submitted", now);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new(ModerationOutcome.Saved, Receipt(row));
    }
    public async Task<ReportReceipt?> ReadOwnAsync(Guid actor, Guid session, Guid report, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Public(actor, session, ct)) return null;
        var row = await db.Set<JobReportRecord>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == report && r.ReporterId == actor, ct);
        await tx.CommitAsync(ct);
        return row is null ? null : Receipt(row);
    }
    public async Task<ReportPage?> ListReportsAsync(Guid actor, Guid session, string? status, Guid? after, int limit, CancellationToken ct)
    {
        if (!ModerationPolicy.ValidStatus(status) || limit is < 1 or > 50 || after == Guid.Empty) return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Staff(actor, session, StaffPermission.ReviewReports, ct)) return null;
        var q = db.Set<JobReportRecord>().AsNoTracking();
        if (status != null) q = q.Where(r => r.Status == status);
        if (after is { } id) q = q.Where(r => r.Id.CompareTo(id) > 0);
        var rows = await q.OrderBy(r => r.Id).Take(limit + 1).Select(r => new StaffReport(r.Id, r.JobId, r.ReporterId, r.Category, r.Description, r.Status, r.Revision, r.CreatedAt)).ToListAsync(ct);
        var more = rows.Count > limit; if (more) rows.RemoveAt(rows.Count - 1);
        await tx.CommitAsync(ct); return new(rows, more ? rows[^1].Id : null);
    }
    public async Task<ReportResult> DecideAsync(Guid actor, Guid session, Guid report, long revision, string? command, string? reason, CancellationToken ct)
    {
        if (revision < 0 || revision == long.MaxValue || command is not ("BeginReview" or "Resolve" or "Dismiss") || !ModerationPolicy.ValidReason(reason)) return new(ModerationOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Staff(actor, session, StaffPermission.ReviewReports, ct)) return new(ModerationOutcome.Forbidden);
        var row = (await db.Set<JobReportRecord>().FromSqlInterpolated($"SELECT * FROM recruitment.\"JobReports\" WHERE \"Id\" = {report} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (row is null) return new(ModerationOutcome.NotFound);
        var next = ModerationPolicy.Next(row.Status, command);
        if (row.Revision != revision || next is null) return new(ModerationOutcome.Conflict);
        row.Status = next; row.Revision++;
        var now = clock.GetUtcNow();
        Decision(actor, report, null, command!, reason!, row.Revision, now);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new(ModerationOutcome.Saved, Receipt(row));
    }
    public async Task<IReadOnlyList<ModerationDecision>?> ReportHistoryAsync(Guid actor, Guid session, Guid report, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Staff(actor, session, StaffPermission.ReviewReports, ct) || !await db.Set<JobReportRecord>().AnyAsync(r => r.Id == report, ct)) return null;
        var rows = await db.Set<ModerationDecisionRecord>().Where(d => d.ReportId == report).OrderBy(d => d.Revision)
            .Select(d => new ModerationDecision(d.ActorId, d.Action, d.Reason, d.Revision, d.OccurredAt)).ToListAsync(ct);
        await tx.CommitAsync(ct); return rows;
    }
    public async Task<AccountState?> ReadAccountAsync(Guid actor, Guid session, Guid user, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Staff(actor, session, StaffPermission.ManageUsers, ct)) return null;
        var row = await db.PublicAccounts.AsNoTracking().SingleOrDefaultAsync(a => a.UserId == user, ct);
        await tx.CommitAsync(ct); return row is null ? null : State(row);
    }
    public async Task<AccountResult> ChangeAccountAsync(Guid actor, Guid session, Guid user, long revision, bool suspended, string? reason, CancellationToken ct)
    {
        if (revision < 0 || revision == long.MaxValue || actor == user || !ModerationPolicy.ValidReason(reason)) return new(ModerationOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Staff(actor, session, StaffPermission.ManageUsers, ct)) return new(ModerationOutcome.Forbidden);
        await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {user} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        var row = await db.PublicAccounts.SingleOrDefaultAsync(a => a.UserId == user, ct);
        if (row is null || await db.StaffAccounts.AnyAsync(a => a.UserId == user, ct)) return new(ModerationOutcome.NotFound);
        if (row.Erased || row.ModerationRevision != revision || row.Suspended == suspended) return new(ModerationOutcome.Conflict);
        var now = clock.GetUtcNow();
        row.Suspended = suspended; row.ModerationRevision++;
        // Both suspension and reinstatement revoke every old family; reinstatement requires new login.
        await db.PublicSessions.Where(s => s.UserId == user && s.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, x => x.CreatedAt > now ? x.CreatedAt : now), ct);
        Decision(actor, null, user, suspended ? "Suspend" : "Reinstate", reason!, row.ModerationRevision, now);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(ModerationOutcome.Saved, State(row));
    }
    private void Decision(Guid actor, Guid? report, Guid? user, string action, string reason, long revision, DateTimeOffset now)
    {
        db.Add(new ModerationDecisionRecord { Id = Guid.NewGuid(), ReportId = report, AccountUserId = user, ActorId = actor, Action = action, Reason = reason.Trim(), Revision = revision, OccurredAt = now });
        Audit(actor, report ?? user!.Value, (report.HasValue ? "Report." : "Account.") + action, now);
    }
    private void Audit(Guid actor, Guid target, string action, DateTimeOffset now) => db.AuditEvents.Add(new() { Id = Guid.NewGuid(), ActorUserId = actor, TargetId = target, Action = action, OccurredAt = now });
    private static ReportReceipt Receipt(JobReportRecord r) => new(r.Id, r.JobId, r.Status, r.CreatedAt);
    private static AccountState State(PublicAccountRecord a) => new(a.UserId, a.Kind, a.Suspended, a.ModerationRevision);
}
