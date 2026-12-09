using System.Security.Cryptography;
using System.Text.Json;
using AlRabee.Application.Contracts.Idempotency;
using AlRabee.Application.Staffing;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Staffing;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Staffing;

public sealed class EfStaffingRequests(AlRabeeDbContext db, TimeProvider clock) : IStaffingRequests
{
    private Task<bool> IsEmployer(Guid actor, CancellationToken ct) =>
        (from p in db.PublicAccounts.AsNoTracking()
         join u in db.Users.AsNoTracking() on p.UserId equals u.Id
         where p.UserId == actor && p.Kind == "Employer" && !p.Suspended && u.EmailConfirmed
         select p).AnyAsync(ct);

    private async Task<bool> IsStaff(Guid actor, Guid session, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return await db.StaffAccounts.AnyAsync(a => a.UserId == actor && a.Enabled, ct) &&
            await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) &&
            !await db.PublicAccounts.AnyAsync(p => p.UserId == actor, ct) &&
            await db.StaffSessions.AnyAsync(s => s.UserId == actor && s.Id == session && s.RevokedAt == null && s.CreatedAt <= now && s.ExpiresAt > now, ct) &&
            await db.StaffPermissions.AnyAsync(p => p.UserId == actor && p.Permission == (int)StaffPermission.ReviewStaffing, ct);
    }

    // Match the audit/coordination lock order; logout updates this same session row.
    private async Task<bool> LockStaffSession(Guid actor, Guid session, CancellationToken ct)
    {
        await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {actor} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct);
        return await IsStaff(actor, session, ct);
    }

    private Task<bool> IsMember(Guid actor, Guid org, CancellationToken ct) =>
        db.Memberships.AnyAsync(m => m.UserId == actor && m.OrganizationId == org, ct);

    private async Task LockActor(Guid actor, bool staff, CancellationToken ct)
    {
        if (staff)
            _ = await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        else
            _ = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
    }

    private async Task<string?> LockOrganization(Guid org, CancellationToken ct) =>
        (await db.Organizations.FromSqlInterpolated($"SELECT * FROM recruitment.\"Organizations\" WHERE \"Id\" = {org} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault()?.Status;

    private async Task<StaffingRequestRecord?> LockRequest(Guid id, CancellationToken ct) =>
        (await db.StaffingRequests.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffingRequests\" WHERE \"Id\" = {id} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault();

    public async Task<StaffingResult> SubmitAsync(Guid employer, Guid organization, string key, StaffingDetails details, CancellationToken ct)
    {
        if (IdempotencyKey.Create(key).IsFailure) return new(StaffingOutcome.Invalid);
        var payload = details.WorkMode is null
            ? JsonSerializer.SerializeToUtf8Bytes(new { details.Title, details.Headcount, details.City, details.EmploymentType, details.Requirements })
            : JsonSerializer.SerializeToUtf8Bytes(details);
        var fingerprint = Convert.ToHexString(SHA256.HashData(payload));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockActor(employer, false, ct);
        if (!await IsEmployer(employer, ct)) return new(StaffingOutcome.Forbidden);
        var status = await LockOrganization(organization, ct);
        if (status is null || !await IsMember(employer, organization, ct)) return new(StaffingOutcome.NotFound);
        if (status == "Suspended") return new(StaffingOutcome.Forbidden);
        var receipt = await db.Set<StaffingSubmissionRecord>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.ActorUserId == employer && x.OrganizationId == organization && x.Key == key, ct);
        if (receipt is not null)
        {
            if (receipt.Fingerprint != fingerprint) return new(StaffingOutcome.Conflict);
            var prior = await db.StaffingRequests.AsNoTracking().SingleAsync(x => x.Id == receipt.StaffingRequestId, ct);
            return new(StaffingOutcome.Replayed, await Snapshot(prior, ct));
        }
        if (await db.StaffingRequests.CountAsync(x => x.OrganizationId == organization && x.Status != "Cancelled" && x.Status != "Rejected", ct) >= 100)
            return new(StaffingOutcome.Quota);
        var now = clock.GetUtcNow();
        var row = new StaffingRequestRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization,
            SubmittedByUserId = employer,
            Status = "Submitted",
            Revision = 0,
            CreatedAt = now,
            UpdatedAt = now
        };
        Apply(row, details);
        db.StaffingRequests.Add(row);
        db.Set<StaffingSubmissionRecord>().Add(new StaffingSubmissionRecord
        {
            ActorUserId = employer,
            OrganizationId = organization,
            Key = key,
            Fingerprint = fingerprint,
            StaffingRequestId = row.Id
        });
        Audit(employer, row, "Staffing.Submitted", now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(StaffingOutcome.Saved, await Snapshot(row, ct));
    }

    private async Task<IQueryable<StaffingRequestRecord>?> Visible(Guid actor, Guid? session, CancellationToken ct)
    {
        var rows = db.StaffingRequests.AsNoTracking();
        if (session is { } id)
        {
            await LockActor(actor, true, ct);
            return await LockStaffSession(actor, id, ct) ? rows : null;
        }
        if (!await IsEmployer(actor, ct)) return null;
        // Owners may read their existing requests after suspension, but cannot mutate them.
        return rows.Where(r => db.Memberships.Any(m => m.UserId == actor && m.OrganizationId == r.OrganizationId));
    }

    public async Task<IReadOnlyList<StaffingSnapshot>?> ListAsync(Guid actor, Guid? staffSession, Guid? organization, Guid? after, CancellationToken ct)
    {
        await using var tx = staffSession.HasValue ? await db.Database.BeginTransactionAsync(ct) : null;
        var query = await Visible(actor, staffSession, ct);
        if (query is null) return null;
        if (organization is { } org) query = query.Where(r => r.OrganizationId == org);
        if (after is { } id) query = query.Where(r => r.Id.CompareTo(id) > 0);
        var rows = await query.OrderBy(r => r.Id).Take(50).ToListAsync(ct);
        var result = new List<StaffingSnapshot>(rows.Count);
        foreach (var row in rows) result.Add(await Snapshot(row, ct));
        if (tx is not null) await tx.CommitAsync(ct);
        return result;
    }

    public async Task<StaffingSnapshot?> ReadAsync(Guid actor, Guid? staffSession, Guid id, CancellationToken ct)
    {
        await using var tx = staffSession.HasValue ? await db.Database.BeginTransactionAsync(ct) : null;
        var query = await Visible(actor, staffSession, ct);
        if (query is null) return null;
        var row = await query.SingleOrDefaultAsync(r => r.Id == id, ct);
        var result = row is null ? null : await Snapshot(row, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return result;
    }

    public async Task<StaffingResult> ChangeAsync(Guid actor, Guid? staffSession, Guid id, long revision, StaffingCommand command,
        string reason, StaffingDetails? clarification, CancellationToken ct)
    {
        if (!StaffingLifecycle.ValidReason(reason) || revision < 0 || revision == long.MaxValue ||
            (command == StaffingCommand.Clarify) != (clarification is not null)) return new(StaffingOutcome.Invalid);
        var staff = staffSession.HasValue;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockActor(actor, staff, ct);
        if (staff ? !await LockStaffSession(actor, staffSession!.Value, ct) : !await IsEmployer(actor, ct))
            return new(StaffingOutcome.Forbidden);
        var org = await db.StaffingRequests.AsNoTracking().Where(x => x.Id == id).Select(x => (Guid?)x.OrganizationId).SingleOrDefaultAsync(ct);
        if (org is null) return new(StaffingOutcome.NotFound);
        var status = await LockOrganization(org.Value, ct);
        if (status is null || (!staff && !await IsMember(actor, org.Value, ct))) return new(StaffingOutcome.NotFound);
        if (status == "Suspended" && (!staff || command == StaffingCommand.Approve)) return new(StaffingOutcome.Forbidden);
        var row = await LockRequest(id, ct);
        if (row is null || row.OrganizationId != org) return new(StaffingOutcome.NotFound);
        // A session may expire while waiting for organization/request locks.
        if (staff && !await IsStaff(actor, staffSession!.Value, ct)) return new(StaffingOutcome.Forbidden);
        if (row.Revision != revision) return new(StaffingOutcome.Conflict);
        var next = StaffingLifecycle.Next(row.Status, command, staff);
        if (next is null) return new(StaffingOutcome.Conflict);
        if (command == StaffingCommand.Cancel && await db.Jobs.AnyAsync(j => j.StaffingRequestId == id &&
            j.Status != "Closed" && j.Status != "Rejected", ct)) return new(StaffingOutcome.Conflict);
        var now = clock.GetUtcNow();
        if (now <= row.UpdatedAt) now = row.UpdatedAt.AddTicks(10);
        if (clarification is not null) Apply(row, clarification);
        if (staff)
            db.StaffingDecisions.Add(new StaffingDecisionRecord
            {
                Id = Guid.NewGuid(),
                StaffingRequestId = id,
                AdminUserId = actor,
                FromStatus = row.Status,
                ToStatus = next,
                Reason = reason.Trim(),
                OccurredAt = now
            });
        else
            db.Set<StaffingEmployerActionRecord>().Add(new StaffingEmployerActionRecord
            {
                Id = Guid.NewGuid(),
                StaffingRequestId = id,
                ActorUserId = actor,
                Revision = revision + 1,
                FromStatus = row.Status,
                ToStatus = next,
                Reason = reason.Trim(),
                OccurredAt = now
            });
        row.Status = next;
        row.Revision++;
        row.UpdatedAt = now;
        Audit(actor, row, "Staffing." + command, now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(StaffingOutcome.Saved, await Snapshot(row, ct));
    }

    public async Task<IReadOnlyList<StaffingHistoryItem>?> HistoryAsync(Guid actor, Guid staffSession, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockActor(actor, true, ct);
        if (!await LockStaffSession(actor, staffSession, ct) || !await db.StaffingRequests.AnyAsync(x => x.Id == id, ct)) return null;
        var staff = db.StaffingDecisions.AsNoTracking().Where(x => x.StaffingRequestId == id)
            .OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Take(100)
            .Select(x => new StaffingHistoryItem(x.AdminUserId, "Staff", x.FromStatus, x.ToStatus, x.Reason, x.OccurredAt));
        var employer = db.Set<StaffingEmployerActionRecord>().AsNoTracking().Where(x => x.StaffingRequestId == id)
            .OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Take(100)
            .Select(x => new StaffingHistoryItem(x.ActorUserId, "Employer", x.FromStatus, x.ToStatus, x.Reason, x.OccurredAt));
        // Each source is bounded before in-memory merge; return most recent 100 events.
        var left = await staff.ToListAsync(ct);
        var right = await employer.ToListAsync(ct);
        var result = left.Concat(right).OrderByDescending(x => x.OccurredAt).Take(100).ToArray();
        await tx.CommitAsync(ct);
        return result;
    }

    private async Task<StaffingSnapshot> Snapshot(StaffingRequestRecord row, CancellationToken ct)
    {
        var message = row.Status == "NeedsInformation" ? await db.StaffingDecisions.AsNoTracking()
            .Where(x => x.StaffingRequestId == row.Id && x.ToStatus == "NeedsInformation")
            .OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Select(x => x.Reason).FirstOrDefaultAsync(ct) : null;
        return new StaffingSnapshot(row.Id, row.OrganizationId, row.Title, row.Headcount, row.City, row.EmploymentType,
            row.Requirements, row.Status, row.Revision, row.CreatedAt, row.UpdatedAt, message, row.WorkMode);
    }

    private void Audit(Guid actor, StaffingRequestRecord row, string action, DateTimeOffset now) =>
        db.AuditEvents.Add(new AuditEventRecord
        {
            Id = Guid.NewGuid(),
            ActorUserId = actor,
            OrganizationId = row.OrganizationId,
            TargetId = row.Id,
            Action = action,
            OccurredAt = now
        });

    private static void Apply(StaffingRequestRecord row, StaffingDetails details)
    {
        row.Title = details.Title; row.Headcount = details.Headcount; row.City = details.City;
        row.EmploymentType = details.EmploymentType; row.Requirements = details.Requirements; row.WorkMode = details.WorkMode ?? row.WorkMode;
    }
}
