using System.Security.Cryptography;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Applications;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Domain.Candidates;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Candidates;

public sealed class EfCandidateDocuments(AlRabeeDbContext db, CvStorage storage, ICvScanner scanner, TimeProvider clock) : ICandidateDocuments
{
    private Task<bool> IsCandidate(Guid id, CancellationToken ct) =>
        (from a in db.PublicAccounts.AsNoTracking()
         join u in db.Users.AsNoTracking() on a.UserId equals u.Id
         where a.UserId == id && a.Kind == "Candidate" && !a.Suspended && u.EmailConfirmed
         select a).AnyAsync(ct);

    private async Task LockUser(Guid id, CancellationToken ct) =>
        _ = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {id} FOR UPDATE").AsNoTracking().ToListAsync(ct);

    private IQueryable<Entry> Entries() =>
        from d in db.Documents join s in db.Set<DocumentSecurityRecord>() on d.Id equals s.DocumentId select new Entry { Document = d, Security = s };

    public async Task<IReadOnlyList<CvMetadata>?> ListAsync(Guid ownerId, CancellationToken ct)
    {
        if (!await IsCandidate(ownerId, ct)) return null;
        var rows = await Entries().AsNoTracking().Where(x => x.Document.UserId == ownerId && x.Security.Status != "Deleted")
            .OrderByDescending(x => x.Document.CreatedAt).Take(CvPolicy.MaximumDocuments).ToListAsync(ct);
        return rows.Select(Metadata).ToArray();
    }

    public Task<CvWriteResult> UploadAsync(Guid ownerId, string name, byte[] content, CancellationToken ct) =>
        SaveAsync(ownerId, null, name, content, ct);

    public Task<CvWriteResult> ReplaceAsync(Guid ownerId, Guid previousId, string name, byte[] content, CancellationToken ct) =>
        SaveAsync(ownerId, previousId, name, content, ct);

    private async Task<CvWriteResult> SaveAsync(Guid ownerId, Guid? previousId, string name, byte[] content, CancellationToken ct)
    {
        if (!CvPolicy.ValidName(name) || !CvPolicy.LooksLikePdf(content)) return new(CvWriteOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockUser(ownerId, ct);
        if (!await IsCandidate(ownerId, ct)) return new(CvWriteOutcome.Forbidden);
        Entry? previous = null;
        if (previousId is { } target)
        {
            previous = await Entries().SingleOrDefaultAsync(x => x.Document.Id == target && x.Document.UserId == ownerId &&
                x.Security.Status != "Deleted", ct);
            if (previous is null) return new(CvWriteOutcome.NotFound);
            if (await db.Applications.AnyAsync(x => x.DocumentId == target, ct)) return new(CvWriteOutcome.InUse);
        }
        if (previous is null && await Entries().CountAsync(x => x.Document.UserId == ownerId && x.Security.Status != "Deleted", ct) >= CvPolicy.MaximumDocuments)
            return new(CvWriteOutcome.Quota);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock_shared(160016)", ct);
        var id = Guid.NewGuid();
        var now = clock.GetUtcNow();
        var digest = Convert.ToHexString(SHA256.HashData(content));
        try { await storage.WriteAsync(id, content, ct); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(CvWriteOutcome.Unavailable); }
        // Never expose the bytes until a successful scan and metadata commit.
        var scan = await scanner.ScanAsync(content, ct);
        if (previous is not null && scan != CvScanOutcome.Clean)
        {
            // Replacement must not sacrifice the existing document for an unverified upload.
            try { storage.Delete(id); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(CvWriteOutcome.Unavailable); }
            return new(scan == CvScanOutcome.Infected ? CvWriteOutcome.Invalid : CvWriteOutcome.Unavailable);
        }
        var document = new DocumentRecord
        {
            Id = id,
            UserId = ownerId,
            StorageKey = CvStorage.Key(id),
            OriginalName = name,
            ContentType = "application/pdf",
            SizeBytes = content.Length,
            CreatedAt = now
        };
        var security = new DocumentSecurityRecord { DocumentId = id, Digest = digest };
        ApplyScan(security, scan, clock.GetUtcNow());
        db.Documents.Add(document);
        db.Set<DocumentSecurityRecord>().Add(security);
        if (previous is not null) previous.Security.Status = "Deleted";
        // A failed or ambiguous commit may leave a private orphan; do not delete on uncertain commit.
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        if (previous is not null)
        {
            // The old document is already inaccessible. A physical erasure failure is retriable by the owner.
            try { storage.Delete(previous.Document.Id); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* Tombstone retained for erasure. */ }
        }
        return new(CvWriteOutcome.Saved, Metadata(new Entry { Document = document, Security = security }));
    }

    public async Task<CvWriteResult> RescanAsync(Guid ownerId, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockUser(ownerId, ct);
        if (!await IsCandidate(ownerId, ct)) return new(CvWriteOutcome.Forbidden);
        var row = await Entries().SingleOrDefaultAsync(x => x.Document.Id == id && x.Document.UserId == ownerId && x.Security.Status == "Quarantined", ct);
        if (row is null) return new(CvWriteOutcome.NotFound);
        var bytes = await Read(row, ct);
        if (bytes is null) return new(CvWriteOutcome.Unavailable);
        ApplyScan(row.Security, await scanner.ScanAsync(bytes, ct), clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(CvWriteOutcome.Saved, Metadata(row));
    }

    public async Task<CvDownload?> DownloadAsync(Guid ownerId, Guid id, CancellationToken ct)
    {
        if (!await IsCandidate(ownerId, ct)) return null;
        var row = await Entries().AsNoTracking().SingleOrDefaultAsync(x => x.Document.Id == id &&
            x.Document.UserId == ownerId && x.Security.Status == "Clean", ct);
        return await Download(row, ct);
    }

    public async Task<CvDownload?> DownloadStaffAsync(Guid actorId, Guid sessionId, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var staff = (await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" = {actorId} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\"={sessionId} AND \"UserId\"={actorId} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        var now = clock.GetUtcNow();
        if (staff is not { Enabled: true } ||
            !await db.Users.AnyAsync(x => x.Id == actorId && x.EmailConfirmed, ct) ||
            await db.PublicAccounts.AnyAsync(x => x.UserId == actorId, ct) ||
            !await db.StaffSessions.AnyAsync(s => s.Id == sessionId && s.UserId == actorId && s.RevokedAt == null && s.CreatedAt <= now && s.ExpiresAt > now, ct) ||
            !await db.StaffPermissions.AnyAsync(p => p.UserId == actorId && p.Permission == (int)StaffPermission.ReadCandidateDocuments, ct) ||
            !await db.StaffPermissions.AnyAsync(p => p.UserId == actorId && p.Permission == (int)StaffPermission.ManageApplications, ct))
            return null;
        var row = await Entries().AsNoTracking().SingleOrDefaultAsync(x => x.Document.Id == id && x.Security.Status == "Clean", ct);
        if (row is null || !await (from a in db.Applications
                                   join snap in db.Set<ApplicationCvSnapshotRecord>() on a.Id equals snap.ApplicationId
                                   where a.DocumentId == id && a.CandidateId == row.Document.UserId && snap.ConsentVersion == ApplicationSubmission.ConsentVersion &&
                                       snap.Digest == row.Security.Digest && snap.SizeBytes == row.Document.SizeBytes && snap.OriginalName == row.Document.OriginalName
                                   select a).AnyAsync(ct)) return null;
        var file = await Download(row, ct);
        if (file is null) return null;
        db.AuditEvents.Add(new AuditEventRecord { Id = Guid.NewGuid(), ActorUserId = actorId, Action = "Staff.CvDownloaded", TargetId = id, OccurredAt = now });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return file;
    }

    public async Task<CvWriteOutcome> DeleteAsync(Guid ownerId, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockUser(ownerId, ct);
        if (!await IsCandidate(ownerId, ct)) return CvWriteOutcome.Forbidden;
        var row = await Entries().SingleOrDefaultAsync(x => x.Document.Id == id && x.Document.UserId == ownerId, ct);
        if (row is null) return CvWriteOutcome.NotFound;
        if (await db.Applications.AnyAsync(x => x.DocumentId == id, ct)) return CvWriteOutcome.InUse;
        // Tombstone first; physical erasure may be retried safely, and no subsequent download is allowed.
        row.Security.Status = "Deleted";
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        try { storage.Delete(id); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return CvWriteOutcome.Unavailable; }
        return CvWriteOutcome.Saved;
    }

    private static void ApplyScan(DocumentSecurityRecord security, CvScanOutcome result, DateTimeOffset now)
    {
        security.Status = result switch { CvScanOutcome.Clean => "Clean", CvScanOutcome.Infected => "Rejected", _ => "Quarantined" };
        security.ScannedAt = result == CvScanOutcome.Unavailable ? null : now;
    }

    private async Task<byte[]?> Read(Entry row, CancellationToken ct)
    {
        if (row.Document.StorageKey != CvStorage.Key(row.Document.Id)) return null;
        try { return await storage.ReadVerifiedAsync(row.Document.Id, row.Document.SizeBytes, row.Security.Digest, ct); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private async Task<CvDownload?> Download(Entry? row, CancellationToken ct)
    {
        if (row is null || !CvPolicy.ValidName(row.Document.OriginalName)) return null;
        var bytes = await Read(row, ct);
        return bytes is null ? null : new CvDownload(row.Document.OriginalName, bytes);
    }

    private sealed class Entry
    {
        public required DocumentRecord Document { get; init; }
        public required DocumentSecurityRecord Security { get; init; }
    }
    private static CvMetadata Metadata(Entry row) => new(row.Document.Id, row.Document.OriginalName, row.Document.SizeBytes,
        row.Security.Status, row.Document.CreatedAt);
}
