using AlRabee.Application.Jobs;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Jobs;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Jobs;

public sealed class EfStaffJobs(AlRabeeDbContext db, TimeProvider clock) : IStaffJobs
{
    private static readonly int[] ReadGrants = [(int)StaffPermission.PrepareJob, (int)StaffPermission.PublishJob,
        (int)StaffPermission.EditJob, (int)StaffPermission.CloseJob, (int)StaffPermission.ManageApplications];

    private async Task<bool> Authorized(Guid actor, Guid session, StaffPermission? permission, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return await db.StaffAccounts.AnyAsync(a => a.UserId == actor && a.Enabled, ct) &&
            await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) &&
            !await db.PublicAccounts.AnyAsync(p => p.UserId == actor, ct) &&
            await db.StaffSessions.AnyAsync(s => s.UserId == actor && s.Id == session && s.RevokedAt == null && s.CreatedAt <= now && s.ExpiresAt > now, ct) &&
            await db.StaffPermissions.AnyAsync(p => p.UserId == actor &&
                (permission.HasValue ? p.Permission == (int)permission.Value : ReadGrants.Contains(p.Permission)), ct);
    }

    private async Task LockStaff(Guid actor, Guid session, CancellationToken ct)
    {
        _ = await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);

        await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
    }

    // The global order matches BE-18: actor -> organization -> staffing request -> job.
    private async Task<(StaffingRequestRecord? Request, string? OrganizationStatus)> LockOrigin(Guid staffingId, CancellationToken ct)
    {
        var org = await db.StaffingRequests.AsNoTracking().Where(x => x.Id == staffingId)
            .Select(x => (Guid?)x.OrganizationId).SingleOrDefaultAsync(ct);
        if (org is null) return (null, null);
        var organization = (await db.Organizations.FromSqlInterpolated($"SELECT * FROM recruitment.\"Organizations\" WHERE \"Id\" = {org.Value} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var request = (await db.StaffingRequests.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffingRequests\" WHERE \"Id\" = {staffingId} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        return request?.OrganizationId == org ? (request, organization?.Status) : (null, null);
    }

    public async Task<JobResult> CreateAsync(Guid actor, Guid session, Guid staffingId, JobDetails details, string reason, CancellationToken ct)
    {
        if (!JobLifecycle.ValidReason(reason)) return new(JobOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockStaff(actor, session, ct);
        if (!await Authorized(actor, session, StaffPermission.PrepareJob, ct)) return new(JobOutcome.Forbidden);
        var origin = await LockOrigin(staffingId, ct);
        if (origin.Request is null) return new(JobOutcome.NotFound);
        if (!await Authorized(actor, session, StaffPermission.PrepareJob, ct)) return new(JobOutcome.Forbidden);
        if (origin.Request.Status != "Approved" || origin.OrganizationStatus != "Verified") return new(JobOutcome.Conflict);
        if (await db.Jobs.AnyAsync(j => j.StaffingRequestId == staffingId && j.Status != "Closed" && j.Status != "Rejected", ct))
            return new(JobOutcome.Conflict);
        var now = clock.GetUtcNow();
        if (details.ExpiresAt <= now) return new(JobOutcome.Invalid);
        var job = new JobRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = origin.Request.OrganizationId,
            StaffingRequestId = staffingId,
            CreatedByAdminId = actor,
            Status = "Draft",
            Revision = 0,
            CreatedAt = now
        };
        Apply(job, details);
        db.Jobs.Add(job);
        Record(actor, job, "Create", null, reason, now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(JobOutcome.Saved, Snapshot(job));
    }

    public Task<JobResult> EditAsync(Guid actor, Guid session, Guid id, long revision, JobDetails details, string reason, CancellationToken ct) =>
        Mutate(actor, session, id, revision, StaffPermission.EditJob, null, details, reason, ct);

    public Task<JobResult> ChangeAsync(Guid actor, Guid session, Guid id, long revision, JobCommand command, string reason, CancellationToken ct) =>
        JobLifecycle.RequiredPermission(command) is { } permission
            ? Mutate(actor, session, id, revision, permission, command, null, reason, ct)
            : Task.FromResult(new JobResult(JobOutcome.Invalid));

    private async Task<JobResult> Mutate(Guid actor, Guid session, Guid id, long revision, StaffPermission permission,
        JobCommand? command, JobDetails? details, string reason, CancellationToken ct)
    {
        if (!JobLifecycle.ValidReason(reason) || revision < 0 || revision == long.MaxValue) return new(JobOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockStaff(actor, session, ct);
        if (!await Authorized(actor, session, permission, ct)) return new(JobOutcome.Forbidden);
        var originId = await db.Jobs.AsNoTracking().Where(x => x.Id == id && x.CreatedByAdminId != null)
            .Select(x => x.StaffingRequestId).SingleOrDefaultAsync(ct);
        if (originId is null) return new(JobOutcome.NotFound);
        var origin = await LockOrigin(originId.Value, ct);
        if (origin.Request is null) return new(JobOutcome.NotFound);
        var job = (await db.Jobs.FromSqlInterpolated($"SELECT * FROM recruitment.\"Jobs\" WHERE \"Id\" = {id} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault();
        if (job is null || job.StaffingRequestId != originId || job.OrganizationId != origin.Request.OrganizationId || job.CreatedByAdminId is null)
            return new(JobOutcome.NotFound);
        if (!await Authorized(actor, session, permission, ct)) return new(JobOutcome.Forbidden);
        if (job.Revision != revision) return new(JobOutcome.Conflict);
        // Closing/rejecting is safe even after cancellation request or suspension.
        if (command is not (JobCommand.Close or JobCommand.Reject) &&
            (origin.Request.Status != "Approved" || origin.OrganizationStatus != "Verified")) return new(JobOutcome.Conflict);
        var from = job.Status;
        var now = clock.GetUtcNow();
        if (details is not null)
        {
            if (!JobLifecycle.CanEdit(from) || details.ExpiresAt <= now || details.ExpiresAt <= job.CreatedAt) return new(JobOutcome.Conflict);
            Apply(job, details);
        }
        else
        {
            var next = JobLifecycle.Next(from, command!.Value);
            if (next is null) return new(JobOutcome.Conflict);
            if (command == JobCommand.Publish)
            {
                if (job.ExpiresAt <= now || now < job.CreatedAt || job.PublishedAt is not null) return new(JobOutcome.Conflict);
                job.PublishedAt = now;
                job.PublishedByAdminId = actor;
            }
            job.Status = next;
        }
        job.Revision++;
        Record(actor, job, command?.ToString() ?? "Edit", from, reason, now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(JobOutcome.Saved, Snapshot(job));
    }

    public async Task<IReadOnlyList<JobSnapshot>?> ListAsync(Guid actor, Guid session, Guid? after, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockStaff(actor, session, ct);
        if (!await Authorized(actor, session, null, ct)) return null;
        var q = CentralJobs();
        if (after is { } id) q = q.Where(x => x.Id.CompareTo(id) > 0);
        var result = (await q.OrderBy(x => x.Id).Take(50).ToListAsync(ct)).Select(Snapshot).ToArray();
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<JobSnapshot?> ReadAsync(Guid actor, Guid session, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockStaff(actor, session, ct);
        if (!await Authorized(actor, session, null, ct)) return null;
        var job = await CentralJobs().SingleOrDefaultAsync(x => x.Id == id, ct);
        await tx.CommitAsync(ct);
        return job is null ? null : Snapshot(job);
    }

    public async Task<IReadOnlyList<JobHistoryItem>?> HistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockStaff(actor, session, ct);
        if (!await Authorized(actor, session, null, ct) || !await CentralJobs().AnyAsync(x => x.Id == id, ct)) return null;
        var result = await db.Set<JobHistoryRecord>().AsNoTracking().Where(x => x.JobId == id).OrderByDescending(x => x.Revision).Take(100)
            .Select(x => new JobHistoryItem(x.Revision, x.ActorUserId, x.Action, x.FromStatus, x.ToStatus, x.Reason, x.OccurredAt)).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return result;
    }

    private IQueryable<JobRecord> CentralJobs() => db.Jobs.AsNoTracking().Where(x => x.StaffingRequestId != null && x.CreatedByAdminId != null);
    private static JobSnapshot Snapshot(JobRecord j) => new(j.Id, j.OrganizationId, j.StaffingRequestId!.Value, j.Title, j.Description,
        j.City, j.EmploymentType, j.Status, j.Revision, j.CreatedAt, j.PublishedAt, j.ExpiresAt, j.CreatedByAdminId!.Value, j.PublishedByAdminId, j.Category, j.MinimumExperienceYears, j.WorkMode);
    private static void Apply(JobRecord j, JobDetails d)
    { j.Title = d.Title; j.Description = d.Description; j.City = d.City; j.EmploymentType = d.EmploymentType; j.ExpiresAt = d.ExpiresAt; j.Category = d.Category; j.MinimumExperienceYears = d.MinimumExperienceYears; j.WorkMode = d.WorkMode ?? j.WorkMode; }
    private void Record(Guid actor, JobRecord j, string action, string? from, string reason, DateTimeOffset now)
    {
        db.Set<JobHistoryRecord>().Add(new JobHistoryRecord
        {
            JobId = j.Id,
            Revision = j.Revision,
            ActorUserId = actor,
            Action = action,
            FromStatus = from,
            ToStatus = j.Status,
            Reason = reason.Trim(),
            OccurredAt = now
        });
        db.AuditEvents.Add(new AuditEventRecord
        {
            Id = Guid.NewGuid(),
            ActorUserId = actor,
            OrganizationId = j.OrganizationId,
            TargetId = j.Id,
            Action = "Job." + action,
            OccurredAt = now
        });
    }
}
