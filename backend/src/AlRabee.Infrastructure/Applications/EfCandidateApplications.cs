using AlRabee.Application.Applications;
using AlRabee.Domain.Applications;
using AlRabee.Domain.Candidates;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Jobs;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Applications;

public sealed class EfCandidateApplications(AlRabeeDbContext db, CvStorage storage, TimeProvider clock) : ICandidateApplications
{
    public async Task<SubmissionResult> SubmitAsync(Guid candidate, Guid session, Guid jobId, ApplicationSubmission input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Same lock as CV mutation and password reset; then session, organization, origin and job.
        var user = (await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {candidate} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if (user is not { EmailConfirmed: true } ||
            !await db.PublicAccounts.AnyAsync(a => a.UserId == candidate && !a.Suspended && a.Kind == "Candidate", ct))
            return new(SubmissionOutcome.Forbidden);
        var auth = (await db.PublicSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"PublicSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {candidate} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var now = clock.GetUtcNow();
        if (auth is null || auth.RevokedAt != null || auth.CreatedAt > now || auth.AccessExpiresAt <= now || auth.ExpiresAt <= now)
            return new(SubmissionOutcome.Forbidden);
        var existing = await db.Applications.AsNoTracking().SingleOrDefaultAsync(a => a.CandidateId == candidate && a.JobId == jobId, ct);
        if (existing is not null)
        {
            // The original submission is immutable; retries never create a new event or overwrite consent.
            var snapshot = await db.Set<ApplicationCvSnapshotRecord>().AsNoTracking().SingleOrDefaultAsync(s => s.ApplicationId == existing.Id, ct);
            // A withdrawn application is final: answering with its receipt would read as a new submission.
            if (existing.Status == "Withdrawn" || existing.DocumentId != input.DocumentId || existing.CoverLetter != input.CoverLetter ||
                snapshot?.ConsentVersion != ApplicationSubmission.ConsentVersion)
                return new(SubmissionOutcome.Conflict);
            await tx.CommitAsync(ct);
            return new(SubmissionOutcome.Replayed, Receipt(existing));
        }
        var origin = await db.Jobs.AsNoTracking().Where(j => j.Id == jobId && j.StaffingRequestId != null)
            .Select(j => new { j.OrganizationId, j.StaffingRequestId }).SingleOrDefaultAsync(ct);
        if (origin is null) return new(SubmissionOutcome.NotFound);
        _ = await db.Organizations.FromSqlInterpolated($"SELECT * FROM recruitment.\"Organizations\" WHERE \"Id\" = {origin.OrganizationId} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        _ = await db.StaffingRequests.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffingRequests\" WHERE \"Id\" = {origin.StaffingRequestId!.Value} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        _ = await db.Jobs.FromSqlInterpolated($"SELECT * FROM recruitment.\"Jobs\" WHERE \"Id\" = {jobId} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        var document = await (from d in db.Documents.AsNoTracking()
                              join s in db.Set<DocumentSecurityRecord>().AsNoTracking() on d.Id equals s.DocumentId
                              where d.Id == input.DocumentId && d.UserId == candidate && s.Status == "Clean"
                              select new { Document = d, Security = s }).SingleOrDefaultAsync(ct);
        now = clock.GetUtcNow();
        if (!await PublicJobVisibility.At(db, now).AnyAsync(j => j.Id == jobId && j.OrganizationId == origin.OrganizationId && j.StaffingRequestId == origin.StaffingRequestId, ct))
            return new(SubmissionOutcome.NotFound);
        if (document is null || !CvPolicy.ValidName(document.Document.OriginalName) ||
            document.Document.ContentType != "application/pdf" || document.Document.StorageKey != CvStorage.Key(input.DocumentId))
            return new(SubmissionOutcome.InvalidDocument);
        try
        {
            var bytes = await storage.ReadVerifiedAsync(input.DocumentId, document.Document.SizeBytes, document.Security.Digest, ct);
            if (bytes is null || !CvPolicy.LooksLikePdf(bytes)) return new(SubmissionOutcome.Unavailable);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(SubmissionOutcome.Unavailable); }
        now = clock.GetUtcNow();
        if (auth.AccessExpiresAt <= now || auth.ExpiresAt <= now) return new(SubmissionOutcome.Forbidden);
        if (!await PublicJobVisibility.At(db, now).AnyAsync(j => j.Id == jobId, ct)) return new(SubmissionOutcome.NotFound);
        var app = new ApplicationRecord
        {
            Id = Guid.NewGuid(),
            CandidateId = candidate,
            JobId = jobId,
            OrganizationId = origin.OrganizationId,
            DocumentId = input.DocumentId,
            CoverLetter = input.CoverLetter,
            Status = "Submitted",
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Applications.Add(app);
        db.Set<ApplicationCvSnapshotRecord>().Add(new()
        {
            ApplicationId = app.Id,
            Digest = document.Security.Digest,
            OriginalName = document.Document.OriginalName,
            SizeBytes = document.Document.SizeBytes,
            ConsentVersion = ApplicationSubmission.ConsentVersion,
            ConsentedAt = now
        });
        db.StatusHistory.Add(new() { Id = Guid.NewGuid(), ApplicationId = app.Id, ActorUserId = candidate, ToStatus = "Submitted", OccurredAt = now, Revision = 0 });
        db.AuditEvents.Add(new AuditEventRecord
        {
            Id = Guid.NewGuid(),
            ActorUserId = candidate,
            OrganizationId = origin.OrganizationId,
            Action = "Application.Submitted",
            TargetId = app.Id,
            OccurredAt = now
        });
        db.Set<ApplicationOutboxRecord>().Add(new() { Id = Guid.NewGuid(), ApplicationId = app.Id, EventType = "Application.Submitted", OccurredAt = now });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(SubmissionOutcome.Created, Receipt(app));
    }

    private static SubmissionReceipt Receipt(ApplicationRecord a) => new(a.Id, a.JobId, a.CreatedAt);
}
