using AlRabee.Application.Coordination;
using AlRabee.Domain.Coordination;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Coordination;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using Microsoft.EntityFrameworkCore;
namespace AlRabee.Infrastructure.Coordination;

public sealed class EfCoordination(AlRabeeDbContext db, TimeProvider clock) : ICoordination
{
    private async Task LockUser(Guid id, CancellationToken ct) =>
        _ = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\"={id} FOR UPDATE").AsNoTracking().ToListAsync(ct);
    private async Task<bool> Auth(Guid actor, Guid session, bool staff, StaffPermission permission, string role, CancellationToken ct)
    {
        if (staff)
        {
            await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\"={actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
            await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\"={session} AND \"UserId\"={actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
            // Evaluate expiry after any wait for the account and session locks.
            var staffNow = clock.GetUtcNow();
            return await db.StaffAccounts.AnyAsync(a => a.UserId == actor && a.Enabled, ct) && await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) &&
                !await db.PublicAccounts.AnyAsync(a => a.UserId == actor, ct) && await db.StaffSessions.AnyAsync(s => s.Id == session && s.UserId == actor && s.RevokedAt == null && s.CreatedAt <= staffNow && s.ExpiresAt > staffNow, ct) &&
                await db.StaffPermissions.AnyAsync(p => p.UserId == actor && p.Permission == (int)permission, ct);
        }
        await LockUser(actor, ct);
        await db.PublicSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"PublicSessions\" WHERE \"Id\"={session} AND \"UserId\"={actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        var now = clock.GetUtcNow();
        return await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) && await db.PublicAccounts.AnyAsync(a => a.UserId == actor && a.Kind == role && !a.Suspended && !a.Erased, ct) &&
            await db.PublicSessions.AnyAsync(s => s.Id == session && s.UserId == actor && s.RevokedAt == null && s.CreatedAt <= now && s.AccessExpiresAt > now && s.ExpiresAt > now, ct);
    }
    private async Task<StaffingRequestRecord?> Request(Guid id, Guid actor, bool staff, bool write, CancellationToken ct)
    {
        var q = await db.StaffingRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
        if (q == null) return null;
        // Staff sends lock the original requester before organization; same ordering as employer writes.
        if (staff && write) await LockUser(q.SubmittedByUserId, ct);
        await db.Organizations.FromSqlInterpolated($"SELECT * FROM recruitment.\"Organizations\" WHERE \"Id\"={q.OrganizationId} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        if (!staff && !await db.Memberships.AnyAsync(m => m.OrganizationId == q.OrganizationId && m.UserId == actor, ct)) return null;
        return (await db.StaffingRequests.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffingRequests\" WHERE \"Id\"={id} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
    }
    public async Task<MessagePage?> MessagesAsync(Guid actor, Guid session, Guid request, bool staff, Guid? after, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 50 || after == Guid.Empty) return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Auth(actor, session, staff, StaffPermission.ReviewStaffing, "Employer", ct) || await Request(request, actor, staff, false, ct) == null) return null;
        var page = await Page(db.Set<StaffingMessageRecord>().Where(m => m.RequestId == request), after, limit, ct);
        await tx.CommitAsync(ct); return page;
    }
    public async Task<MessagePage?> IncomingAsync(Guid actor, Guid session, Guid? after, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 50 || after == Guid.Empty) return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Auth(actor, session, true, StaffPermission.ReviewStaffing, "Employer", ct)) return null;
        var page = await Page(db.Set<StaffingMessageRecord>().Where(m => m.SenderRole == "Employer"), after, limit, ct);
        await tx.CommitAsync(ct); return page;
    }
    private static async Task<MessagePage> Page(IQueryable<StaffingMessageRecord> q, Guid? after, int limit, CancellationToken ct)
    {
        if (after is { } id)
        {
            var anchor = await q.AsNoTracking().Where(m => m.Id == id).Select(m => (DateTimeOffset?)m.CreatedAt).SingleOrDefaultAsync(ct);
            if (anchor == null) return new([], null);
            q = q.Where(m => m.CreatedAt < anchor.Value || (m.CreatedAt == anchor.Value && m.Id.CompareTo(id) < 0));
        }
        var rows = await q.AsNoTracking().OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Take(limit + 1).Select(m => new StaffingMessage(m.Id, m.RequestId, m.SenderRole, m.Body, m.CreatedAt)).ToListAsync(ct);
        var more = rows.Count > limit; if (more) rows.RemoveAt(rows.Count - 1); return new(rows, more ? rows[^1].Id : null);
    }
    public async Task<CoordinationResult<StaffingMessage>> SendAsync(Guid actor, Guid session, Guid request, bool staff, Guid id, string? body, CancellationToken ct)
    {
        if (id == Guid.Empty || !CoordinationPolicy.Text(body, 2000)) return new(CoordinationOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Auth(actor, session, staff, StaffPermission.ReviewStaffing, "Employer", ct)) return new(CoordinationOutcome.Forbidden);
        var origin = await Request(request, actor, staff, true, ct); if (origin == null) return new(CoordinationOutcome.NotFound);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({id.ToString("D")},19))", ct);
        var role = staff ? "Staff" : "Employer";
        var prior = await db.Set<StaffingMessageRecord>().AsNoTracking().SingleOrDefaultAsync(m => m.Id == id, ct);
        if (prior != null) return prior.RequestId == request && prior.ActorId == actor && prior.SenderRole == role && prior.Body == body!.Trim() ? new(CoordinationOutcome.Replayed, Message(prior)) : new(CoordinationOutcome.Conflict);
        if (origin.Status is "Rejected" or "Cancelled" || !staff && await db.Organizations.AnyAsync(o => o.Id == origin.OrganizationId && o.Status == "Suspended", ct)) return new(CoordinationOutcome.Conflict);
        var now = clock.GetUtcNow();
        if (await db.Set<StaffingMessageRecord>().CountAsync(m => m.ActorId == actor && m.CreatedAt >= now.AddHours(-1), ct) >= 100) return new(CoordinationOutcome.Quota);
        var row = new StaffingMessageRecord { Id = id, RequestId = request, ActorId = actor, SenderRole = role, Body = body!.Trim(), CreatedAt = now }; db.Add(row);
        // Notice only to original requester if still an active member; never include message text.
        if (staff && await db.Memberships.AnyAsync(m => m.OrganizationId == origin.OrganizationId && m.UserId == origin.SubmittedByUserId, ct) &&
            await db.PublicAccounts.AnyAsync(a => a.UserId == origin.SubmittedByUserId && a.Kind == "Employer" && !a.Suspended && !a.Erased, ct))
            Notice(origin.SubmittedByUserId, null, "Staffing.Message", "وصل رد من إدارة الربيع بشأن أحد احتياجات التوظيف.", now);
        Audit(actor, origin.OrganizationId, id, "Staffing.MessageSent", now);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(CoordinationOutcome.Saved, Message(row));
    }
    private async Task<ApplicationRecord?> App(Guid id, Guid actor, bool staff, bool lockCandidate, CancellationToken ct)
    {
        var q = await db.Applications.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id && (staff || a.CandidateId == actor), ct);
        if (q == null || !await db.Jobs.AnyAsync(j => j.Id == q.JobId && j.OrganizationId == q.OrganizationId && j.StaffingRequestId != null && j.CreatedByAdminId != null, ct)) return null;
        if (staff && lockCandidate) await LockUser(q.CandidateId, ct);
        return (await db.Applications.FromSqlInterpolated($"SELECT * FROM recruitment.\"Applications\" WHERE \"Id\"={id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
    }
    public async Task<IReadOnlyList<InterviewItem>?> InterviewsAsync(Guid actor, Guid session, Guid application, bool staff, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Auth(actor, session, staff, StaffPermission.CoordinateInterviews, "Candidate", ct) || await App(application, actor, staff, false, ct) == null) return null;
        var rows = await db.Set<InterviewRecord>().AsNoTracking().Where(i => i.ApplicationId == application).OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id).Take(100).ToListAsync(ct);
        await tx.CommitAsync(ct); return rows.Select(Item).ToArray();
    }
    public async Task<IReadOnlyList<InterviewItem>?> InterviewQueueAsync(Guid actor, Guid session, string? status, Guid? after, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Auth(actor, session, true, StaffPermission.CoordinateInterviews, "Candidate", ct)) return null;
        var q = db.Set<InterviewRecord>().AsNoTracking().AsQueryable();
        if (status != null) q = q.Where(i => i.Status == status); if (after is { } id) q = q.Where(i => i.Id.CompareTo(id) > 0);
        var rows = await q.OrderBy(i => i.Id).Take(50).ToListAsync(ct); await tx.CommitAsync(ct); return rows.Select(Item).ToArray();
    }
    public async Task<CoordinationResult<InterviewItem>> InviteAsync(Guid actor, Guid session, Guid application, InterviewInput input, CancellationToken ct)
    {
        if (input.Id == Guid.Empty || input.TimeZone == null || input.Mode == null || !CoordinationPolicy.ValidOffset(input.StartsAt, input.TimeZone) || !CoordinationPolicy.Text(input.Instructions, 1000)) return new(CoordinationOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Auth(actor, session, true, StaffPermission.CoordinateInterviews, "Candidate", ct)) return new(CoordinationOutcome.Forbidden);
        var app = await App(application, actor, true, true, ct); if (app == null) return new(CoordinationOutcome.NotFound);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({input.Id.ToString("D")},20))", ct);
        // PostgreSQL timestamps store microseconds, while .NET accepts 100ns ticks.
        // Use the same canonical instant for replay comparison, validation and persistence.
        var canonical = input.StartsAt.AddTicks(-(input.StartsAt.Ticks % 10));
        var start = canonical.ToUniversalTime();
        var prior = await db.Set<InterviewRecord>().AsNoTracking().SingleOrDefaultAsync(i => i.Id == input.Id, ct);
        if (prior != null) return prior.ApplicationId == application && prior.CreatedBy == actor && prior.StartsAt == start && prior.DurationMinutes == input.DurationMinutes && prior.TimeZone == input.TimeZone && prior.Mode == input.Mode && prior.Instructions == input.Instructions!.Trim() ? new(CoordinationOutcome.Replayed, Item(prior)) : new(CoordinationOutcome.Conflict);
        var now = clock.GetUtcNow();
        if (!CoordinationPolicy.Appointment(canonical, input.DurationMinutes, input.TimeZone, input.Mode, input.Instructions, now)) return new(CoordinationOutcome.Invalid);
        if (app.Status != "Interview" || !await db.PublicAccounts.AnyAsync(a => a.UserId == app.CandidateId && a.Kind == "Candidate" && !a.Suspended && !a.Erased, ct)) return new(CoordinationOutcome.Conflict);
        var end = start.AddMinutes(input.DurationMinutes);
        var active = db.Set<InterviewRecord>().Where(i => i.Status == "Invited" || i.Status == "Confirmed");
        if (await active.AnyAsync(i => i.ApplicationId == application, ct) ||
            await (from i in active join a in db.Applications on i.ApplicationId equals a.Id where a.CandidateId == app.CandidateId && i.StartsAt < end && i.StartsAt.AddMinutes(i.DurationMinutes) > start select i).AnyAsync(ct)) return new(CoordinationOutcome.Conflict);
        var row = new InterviewRecord { Id = input.Id, ApplicationId = application, CreatedBy = actor, StartsAt = start, DurationMinutes = input.DurationMinutes, TimeZone = input.TimeZone, Mode = input.Mode, Instructions = input.Instructions!.Trim(), CreatedAt = now };
        db.Add(row); Record(row, actor, true, app.OrganizationId, now);
        Notice(app.CandidateId, app.Id, "Interview.Invited", "لديك دعوة مقابلة من إدارة الربيع.", now);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(CoordinationOutcome.Saved, Item(row));
    }
    public async Task<CoordinationResult<InterviewItem>> ChangeAsync(Guid actor, Guid session, Guid application, Guid id, bool staff, long revision, string? command, CancellationToken ct)
    {
        if (revision < 0 || revision == long.MaxValue || command is not ("Confirm" or "Decline" or "Cancel" or "Complete")) return new(CoordinationOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Auth(actor, session, staff, StaffPermission.CoordinateInterviews, "Candidate", ct)) return new(CoordinationOutcome.Forbidden);
        var app = await App(application, actor, staff, staff, ct); if (app == null) return new(CoordinationOutcome.NotFound);
        var row = await db.Set<InterviewRecord>().SingleOrDefaultAsync(i => i.ApplicationId == application && i.Id == id, ct); if (row == null) return new(CoordinationOutcome.NotFound);
        var now = clock.GetUtcNow(); var next = CoordinationPolicy.Next(row.Status, command, staff, row.StartsAt, row.StartsAt.AddMinutes(row.DurationMinutes), now);
        if (app.Status != "Interview" || row.Revision != revision || next == null) return new(CoordinationOutcome.Conflict);
        row.Status = next; row.Revision++; Record(row, actor, staff, app.OrganizationId, now);
        if (staff && await db.PublicAccounts.AnyAsync(a => a.UserId == app.CandidateId && !a.Suspended && !a.Erased, ct))
            Notice(app.CandidateId, app.Id, "Interview." + next, next == "Cancelled" ? "تم إلغاء موعد المقابلة." : "تم تسجيل اكتمال المقابلة.", now);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(CoordinationOutcome.Saved, Item(row));
    }
    public async Task<IReadOnlyList<InterviewHistory>?> HistoryAsync(Guid actor, Guid session, Guid application, Guid id, bool staff, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Auth(actor, session, staff, StaffPermission.CoordinateInterviews, "Candidate", ct) || await App(application, actor, staff, false, ct) == null ||
            !await db.Set<InterviewRecord>().AnyAsync(i => i.Id == id && i.ApplicationId == application, ct)) return null;
        var rows = await db.Set<InterviewHistoryRecord>().Where(h => h.InterviewId == id).OrderBy(h => h.Revision).Select(h => new InterviewHistory(h.Revision, h.Status, h.ActorRole, h.OccurredAt)).ToListAsync(ct);
        await tx.CommitAsync(ct); return rows;
    }
    private void Record(InterviewRecord row, Guid actor, bool staff, Guid org, DateTimeOffset now)
    {
        db.Add(new InterviewHistoryRecord { InterviewId = row.Id, Revision = row.Revision, ActorId = actor, ActorRole = staff ? "Staff" : "Candidate", Status = row.Status, OccurredAt = now });
        Audit(actor, org, row.Id, "Interview." + row.Status, now);
    }
    internal static async Task CancelActiveAsync(AlRabeeDbContext db, ApplicationRecord app, Guid actor, bool candidate, DateTimeOffset now, CancellationToken ct)
    {
        var rows = await db.Set<InterviewRecord>().Where(i => i.ApplicationId == app.Id && (i.Status == "Invited" || i.Status == "Confirmed")).ToListAsync(ct);
        foreach (var row in rows)
        {
            row.Status = "Cancelled"; row.Revision++;
            db.Add(new InterviewHistoryRecord { InterviewId = row.Id, Revision = row.Revision, ActorId = actor, ActorRole = candidate ? "Candidate" : "Staff", Status = "Cancelled", OccurredAt = now });
            db.AuditEvents.Add(new() { Id = Guid.NewGuid(), ActorUserId = actor, OrganizationId = app.OrganizationId, TargetId = row.Id, Action = "Interview.ApplicationTerminal", OccurredAt = now });
        }
    }
    private void Notice(Guid user, Guid? app, string type, string body, DateTimeOffset now) => db.Notifications.Add(new() { Id = Guid.NewGuid(), UserId = user, ApplicationId = app, Type = type, Body = body, CreatedAt = now });
    private void Audit(Guid actor, Guid org, Guid id, string action, DateTimeOffset now) => db.AuditEvents.Add(new() { Id = Guid.NewGuid(), ActorUserId = actor, OrganizationId = org, TargetId = id, Action = action, OccurredAt = now });
    private static StaffingMessage Message(StaffingMessageRecord m) => new(m.Id, m.RequestId, m.SenderRole, m.Body, m.CreatedAt);
    private static InterviewItem Item(InterviewRecord i) => new(i.Id, i.ApplicationId, i.StartsAt, i.DurationMinutes, i.TimeZone, i.Mode, i.Instructions, i.Status, i.Revision, i.CreatedAt);
}
