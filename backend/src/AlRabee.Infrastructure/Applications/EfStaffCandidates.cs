using AlRabee.Application.Applications;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Applications;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Candidates;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Applications;

public sealed class EfStaffCandidates(AlRabeeDbContext db, CvStorage storage, TimeProvider clock) : IStaffCandidates
{
    private async Task<bool> Authorized(Guid actor, Guid session, bool cv, CancellationToken ct)
    {
        var staff = (await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var auth = (await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var now = clock.GetUtcNow();
        if (staff is not { Enabled: true } || auth is null || auth.RevokedAt != null || auth.CreatedAt > now || auth.ExpiresAt <= now ||
            !await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) || await db.PublicAccounts.AnyAsync(a => a.UserId == actor, ct))
            return false;
        var grants = await db.StaffPermissions.Where(p => p.UserId == actor).Select(p => p.Permission).ToListAsync(ct);
        return grants.Contains((int)StaffPermission.ManageApplications) && (!cv || grants.Contains((int)StaffPermission.ReadCandidateDocuments));
    }

    private IQueryable<ApplicationRecord> Applications(Guid job) => db.Applications.AsNoTracking().Where(a => a.JobId == job &&
        db.Jobs.Any(j => j.Id == a.JobId && j.OrganizationId == a.OrganizationId && j.CreatedByAdminId != null && j.StaffingRequestId != null) &&
        db.PublicAccounts.Any(p => p.UserId == a.CandidateId && p.Kind == "Candidate"));

    private IQueryable<CandidateRow> Items(Guid job) =>
        from a in Applications(job)
        join u in db.Users.AsNoTracking() on a.CandidateId equals u.Id
        join profile in db.Profiles.AsNoTracking() on u.Id equals profile.UserId into profiles
        from p in profiles.DefaultIfEmpty()
        select new CandidateRow
        {
            ApplicationId = a.Id,
            CandidateId = u.Id,
            DisplayName = u.DisplayName,
            City = p == null ? null : p.City,
            Status = a.Status,
            Revision = a.Revision,
            SubmittedAt = a.CreatedAt
        };

    private sealed class CandidateRow
    {
        public Guid ApplicationId { get; init; }
        public Guid CandidateId { get; init; }
        public string DisplayName { get; init; } = "";
        public string? City { get; init; }
        public string Status { get; init; } = "";
        public long Revision { get; init; }
        public DateTimeOffset SubmittedAt { get; init; }
        public StaffCandidateItem Project() => new(ApplicationId, CandidateId, DisplayName, City, Status, Revision, SubmittedAt);
    }

    public async Task<StaffCandidatePage?> ListAsync(Guid actor, Guid session, Guid job, string? status, DateTimeOffset? before, Guid? beforeId, int limit, CancellationToken ct)
    {
        if (!StaffEvaluationPolicy.ValidStatus(status) || limit is < 1 or > 50 || before.HasValue != beforeId.HasValue || beforeId == Guid.Empty)
            return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(actor, session, false, ct)) return null;
        var q = Items(job);
        if (status != null) q = q.Where(a => a.Status == status);
        if (before is { } time && beforeId is { } id)
            q = q.Where(a => a.SubmittedAt < time || (a.SubmittedAt == time && a.ApplicationId.CompareTo(id) < 0));
        var rows = await q.OrderByDescending(a => a.SubmittedAt).ThenByDescending(a => a.ApplicationId).Take(limit + 1).ToListAsync(ct);
        var more = rows.Count > limit;
        if (more) rows.RemoveAt(rows.Count - 1);
        await tx.CommitAsync(ct);
        return new(rows.Select(r => r.Project()).ToArray(), more ? new(rows[^1].SubmittedAt, rows[^1].ApplicationId) : null);
    }

    public async Task<StaffCandidateDetail?> ReadAsync(Guid actor, Guid session, Guid job, Guid application, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(actor, session, false, ct)) return null;
        var item = await Items(job).SingleOrDefaultAsync(a => a.ApplicationId == application, ct);
        if (item is null) return null;
        var details = await (from a in Applications(job)
                             join p in db.Profiles.AsNoTracking() on a.CandidateId equals p.UserId into profiles
                             from p in profiles.DefaultIfEmpty()
                             where a.Id == application
                             select new
                             {
                                 Headline = p == null ? null : p.Headline,
                                 a.CoverLetter,
                                 Consented = db.Set<ApplicationCvSnapshotRecord>().Any(s => s.ApplicationId == a.Id && s.ConsentVersion == ApplicationSubmission.ConsentVersion)
                             }).SingleAsync(ct);
        Audit(actor, application, "Application.CandidateRead", clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(item.Project(), details.Headline, details.CoverLetter, details.Consented);
    }

    public async Task<CvDownload?> DownloadAsync(Guid actor, Guid session, Guid job, Guid application, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(actor, session, true, ct)) return null;
        var row = await (from a in Applications(job)
                         join d in db.Documents.AsNoTracking() on new { Id = a.DocumentId, UserId = a.CandidateId } equals new { d.Id, d.UserId }
                         join s in db.Set<DocumentSecurityRecord>().AsNoTracking() on d.Id equals s.DocumentId
                         join snap in db.Set<ApplicationCvSnapshotRecord>().AsNoTracking() on a.Id equals snap.ApplicationId
                         where a.Id == application && s.Status == "Clean" && snap.ConsentVersion == ApplicationSubmission.ConsentVersion &&
                             snap.Digest == s.Digest && snap.SizeBytes == d.SizeBytes && snap.OriginalName == d.OriginalName &&
                             d.ContentType == "application/pdf"
                         select new { Document = d, Snapshot = snap }).SingleOrDefaultAsync(ct);
        if (row is null || row.Document.StorageKey != CvStorage.Key(row.Document.Id) || !CvPolicy.ValidName(row.Snapshot.OriginalName)) return null;
        byte[]? bytes;
        try { bytes = await storage.ReadVerifiedAsync(row.Document.Id, row.Snapshot.SizeBytes, row.Snapshot.Digest, ct); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        if (bytes is null || !CvPolicy.LooksLikePdf(bytes) || !await Authorized(actor, session, true, ct)) return null;
        Audit(actor, application, "Application.CvDownloaded", clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(row.Snapshot.OriginalName, bytes);
    }

    public async Task<EvaluationResult> EvaluateAsync(Guid actor, Guid session, Guid job, Guid application, Guid evaluationId, long revision, string? note, CancellationToken ct)
    {
        if (evaluationId == Guid.Empty || revision < 0 || !StaffEvaluationPolicy.ValidNote(note)) return new(EvaluationOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(actor, session, false, ct)) return new(EvaluationOutcome.Forbidden);
        // Serialize the caller-supplied id across applications to make retries safe even across different staff.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({evaluationId.ToString("D")}, 0))", ct);
        var app = (await db.Applications.FromSqlInterpolated($"SELECT * FROM recruitment.\"Applications\" WHERE \"Id\" = {application} AND \"JobId\" = {job} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if (app is null || !await Applications(job).AnyAsync(a => a.Id == application, ct)) return new(EvaluationOutcome.NotFound);
        if (!await Authorized(actor, session, false, ct)) return new(EvaluationOutcome.Forbidden);
        var prior = await db.Set<ApplicationEvaluationRecord>().AsNoTracking().SingleOrDefaultAsync(e => e.Id == evaluationId, ct);
        if (prior != null)
        {
            if (prior.ApplicationId != application || prior.ActorUserId != actor || prior.ApplicationRevision != revision || prior.Note != note!.Trim())
                return new(EvaluationOutcome.Conflict);
            await tx.CommitAsync(ct);
            return new(EvaluationOutcome.Saved, Project(prior));
        }
        if (app.Revision != revision || !StaffEvaluationPolicy.CanEvaluate(app.Status)) return new(EvaluationOutcome.Conflict);
        var entry = new ApplicationEvaluationRecord
        {
            Id = evaluationId,
            ApplicationId = application,
            ActorUserId = actor,
            ApplicationRevision = revision,
            Note = note!.Trim(),
            CreatedAt = clock.GetUtcNow()
        };
        db.Set<ApplicationEvaluationRecord>().Add(entry);
        Audit(actor, application, "Application.Evaluated", entry.CreatedAt);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(EvaluationOutcome.Saved, Project(entry));
    }

    public async Task<IReadOnlyList<StaffEvaluation>?> EvaluationsAsync(Guid actor, Guid session, Guid job, Guid application, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Authorized(actor, session, false, ct) || !await Applications(job).AnyAsync(a => a.Id == application, ct)) return null;
        var rows = await db.Set<ApplicationEvaluationRecord>().AsNoTracking().Where(e => e.ApplicationId == application)
            .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id).Take(100)
            .Select(e => new StaffEvaluation(e.Id, e.ActorUserId, e.ApplicationRevision, e.Note, e.CreatedAt)).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return rows;
    }
    private void Audit(Guid actor, Guid application, string action, DateTimeOffset now) =>
        db.AuditEvents.Add(new AuditEventRecord { Id = Guid.NewGuid(), ActorUserId = actor, TargetId = application, Action = action, OccurredAt = now });
    private static StaffEvaluation Project(ApplicationEvaluationRecord e) => new(e.Id, e.ActorUserId, e.ApplicationRevision, e.Note, e.CreatedAt);
}
