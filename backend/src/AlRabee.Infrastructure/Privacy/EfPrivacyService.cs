using System.Text.Json;
using System.Security.Cryptography;
using AlRabee.Application.Privacy;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Moderation;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Privacy;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Persistence.Records.Moderation;
using AlRabee.Infrastructure.Persistence.Records.Notifications;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Privacy;

public sealed class EfPrivacyService(AlRabeeDbContext db, ICandidateDocuments documents, IDataProtectionProvider protector, TimeProvider clock) : IPrivacyService
{
    private async Task<bool> Public(Guid actor, Guid session, CancellationToken ct)
    {
        await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        await db.PublicSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"PublicSessions\" WHERE \"Id\"={session} AND \"UserId\"={actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        var now = clock.GetUtcNow();
        return await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) &&
            await db.PublicAccounts.AnyAsync(a => a.UserId == actor && !a.Suspended && !a.Erased, ct) &&
            await db.PublicSessions.AnyAsync(s => s.Id == session && s.UserId == actor && s.RevokedAt == null && s.CreatedAt <= now && s.AccessExpiresAt > now && s.ExpiresAt > now, ct);
    }
    private async Task<bool> Staff(Guid actor, Guid session, CancellationToken ct)
    {
        await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\"={session} AND \"UserId\"={actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        var now = clock.GetUtcNow();
        return await db.StaffAccounts.AnyAsync(a => a.UserId == actor && a.Enabled, ct) && await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) &&
            !await db.PublicAccounts.AnyAsync(a => a.UserId == actor, ct) && await db.StaffSessions.AnyAsync(s => s.Id == session && s.UserId == actor && s.RevokedAt == null && s.CreatedAt <= now && s.ExpiresAt > now, ct) &&
            await db.StaffPermissions.AnyAsync(p => p.UserId == actor && p.Permission == (int)StaffPermission.ManagePrivacy, ct);
    }
    public async Task<DataExport?> ExportAsync(Guid actor, Guid session, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        try
        {
            if (!await Public(actor, session, ct)) return null;
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == Npgsql.PostgresErrorCodes.SerializationFailure)
        {
            // A concurrent revocation changed a row in this repeatable-read snapshot.
            return null;
        }
        catch (InvalidOperationException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.SerializationFailure })
        {
            // The Npgsql EF execution strategy wraps transient serialization failures.
            return null;
        }
        var account = await (from u in db.Users join a in db.PublicAccounts on u.Id equals a.UserId where u.Id == actor select new { u.Id, u.DisplayName, a.Email, a.PhoneNumber, a.Kind, u.CreatedAt }).SingleAsync(ct);
        var profile = await db.Profiles.Where(p => p.UserId == actor).Select(p => new { p.Headline, p.Summary, p.City, p.DetailsJson, p.CreatedAt }).SingleOrDefaultAsync(ct);
        var files = await (from d in db.Documents join s in db.Set<DocumentSecurityRecord>() on d.Id equals s.DocumentId where d.UserId == actor && s.Status != "Deleted" select new { d.Id, d.OriginalName, d.SizeBytes, d.CreatedAt, s.Status }).Take(5001).ToListAsync(ct);
        var applications = await db.Applications.Where(a => a.CandidateId == actor).Select(a => new { a.Id, a.JobId, a.Status, a.CreatedAt, a.UpdatedAt, a.CoverLetter }).Take(5001).ToListAsync(ct);
        var saved = await db.SavedJobs.Where(a => a.UserId == actor).Select(a => new { a.JobId, a.CreatedAt }).Take(5001).ToListAsync(ct);
        var notifications = await db.Notifications.Where(n => n.UserId == actor).Select(n => new { n.Type, n.Body, n.CreatedAt, n.ReadAt }).Take(5001).ToListAsync(ct);
        var reports = await db.Set<JobReportRecord>().Where(r => r.ReporterId == actor).Select(r => new { r.Id, r.JobId, r.Category, r.Description, r.Status, r.CreatedAt }).Take(5001).ToListAsync(ct);
        var staffing = await db.StaffingRequests.Where(r => r.SubmittedByUserId == actor).Select(r => new { r.Id, r.OrganizationId, r.Title, r.Headcount, r.City, r.EmploymentType, r.Requirements, r.Status, r.CreatedAt }).Take(5001).ToListAsync(ct);
        var receipts = await db.Set<ErasureRequestRecord>().Where(r => r.UserId == actor).Select(r => new { r.Id, r.Status, r.CreatedAt }).Take(5001).ToListAsync(ct);
        var preference = await db.Set<NotificationPreferenceRecord>().Where(p => p.UserId == actor).Select(p => (bool?)p.ApplicationStatusUpdates).SingleOrDefaultAsync(ct);
        if (new[] { files.Count, applications.Count, saved.Count, notifications.Count, reports.Count, staffing.Count, receipts.Count }.Any(n => n > 5000)) return null;
        var messages = await db.Set<AlRabee.Infrastructure.Persistence.Records.Coordination.StaffingMessageRecord>().Where(m => m.ActorId == actor).Select(m => new { m.Id, m.RequestId, m.Body, m.CreatedAt }).Take(5001).ToListAsync(ct);
        var interviews = await db.Set<AlRabee.Infrastructure.Persistence.Records.Coordination.InterviewRecord>().Where(i => db.Applications.Any(a => a.Id == i.ApplicationId && a.CandidateId == actor)).Select(i => new { i.Id, i.ApplicationId, i.StartsAt, i.DurationMinutes, i.TimeZone, i.Mode, i.Instructions, i.Status, i.CreatedAt }).Take(5001).ToListAsync(ct);
        if (messages.Count > 5000 || interviews.Count > 5000) return null;
        var result = JsonSerializer.SerializeToUtf8Bytes(new { schemaVersion = 1, exportedAt = clock.GetUtcNow(), account, profile, files, applications, saved, notifications, reports, staffing, receipts, messages, interviews, applicationStatusUpdates = preference ?? true });
        Audit(actor, actor, "Privacy.Exported"); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(result);
    }
    public async Task<PrivacyDecisionResult> RequestAsync(Guid actor, Guid session, Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) return new("Invalid");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Public(actor, session, ct)) return new("Forbidden");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({id.ToString("D")}, 0))", ct);
        var prior = await db.Set<ErasureRequestRecord>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
        if (prior != null) return prior.UserId == actor ? new("Replayed", Receipt(prior)) : new("Conflict");
        if (await db.Set<ErasureRequestRecord>().AnyAsync(r => r.UserId == actor && r.Status == "Pending", ct)) return new("Conflict");
        var row = new ErasureRequestRecord { Id = id, UserId = actor, CreatedAt = clock.GetUtcNow() }; db.Add(row);
        Audit(actor, id, "Privacy.ErasureRequested"); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new("Saved", Receipt(row));
    }
    public async Task<PrivacyReceipt?> ReadAsync(Guid actor, Guid session, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Public(actor, session, ct)) return null;
        var row = await db.Set<ErasureRequestRecord>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == id && r.UserId == actor, ct);
        await tx.CommitAsync(ct); return row == null ? null : Receipt(row);
    }
    public async Task<IReadOnlyList<StaffPrivacyReceipt>?> ListAsync(Guid actor, Guid session, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Staff(actor, session, ct)) return null;
        var rows = await db.Set<ErasureRequestRecord>().AsNoTracking().Where(r => r.Status == "Pending").OrderBy(r => r.CreatedAt).ThenBy(r => r.Id).Take(50).ToListAsync(ct);
        await tx.CommitAsync(ct); return rows.Select(r => new StaffPrivacyReceipt(r.UserId, Receipt(r))).ToArray();
    }
    public async Task<PrivacyDecisionResult> DecideAsync(Guid actor, Guid session, Guid id, long revision, bool approve, string? reason, CancellationToken ct)
    {
        if (revision < 0 || !ModerationPolicy.ValidReason(reason)) return new("Invalid");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Staff(actor, session, ct)) return new("Forbidden");
        var row = (await db.Set<ErasureRequestRecord>().FromSqlInterpolated($"SELECT * FROM recruitment.\"ErasureRequests\" WHERE \"Id\" = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (row == null) return new("NotFound");
        if (row.Revision != revision || row.Status != "Pending") return new("Conflict");
        await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {row.UserId} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        var account = await db.PublicAccounts.SingleAsync(a => a.UserId == row.UserId, ct);
        if (approve)
        {
            var now = clock.GetUtcNow(); var user = row.UserId;
            // Preserve application-linked evidence and organizational records; erase nonessential personal data.
            await db.Profiles.Where(p => p.UserId == user).ExecuteDeleteAsync(ct);
            await db.EmailVerifications.Where(p => p.UserId == user).ExecuteDeleteAsync(ct);
            await db.PasswordRecoveries.Where(p => p.UserId == user).ExecuteDeleteAsync(ct);
            await db.SavedJobs.Where(p => p.UserId == user).ExecuteDeleteAsync(ct);
            await db.Notifications.Where(p => p.UserId == user).ExecuteDeleteAsync(ct);
            await db.Set<NotificationPreferenceRecord>().Where(p => p.UserId == user).ExecuteDeleteAsync(ct);
            await db.Set<DocumentSecurityRecord>().Where(s => db.Documents.Any(d => d.Id == s.DocumentId && d.UserId == user) && !db.Applications.Any(a => a.DocumentId == s.DocumentId)).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Deleted"), ct);
            await db.PublicSessions.Where(s => s.UserId == user && s.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, x => x.CreatedAt > now ? x.CreatedAt : now), ct);
            // Reserve a unique synthetic identity; cannot authenticate or recover a password.
            var alias = "erased-" + user.ToString("N") + "@example.invalid";
            await db.Users.Where(u => u.Id == user).ExecuteUpdateAsync(s => s.SetProperty(u => u.DisplayName, "Erased account").SetProperty(u => u.NormalizedEmail, alias.ToUpperInvariant()).SetProperty(u => u.PasswordHash, (string?)null).SetProperty(u => u.EmailConfirmed, false), ct);
            account.Email = alias; account.PhoneNumber = null; account.Suspended = true; account.Erased = true; account.ModerationRevision++;
        }
        row.Status = approve ? "RestrictedErasure" : "Rejected"; row.Revision++; row.DecidedBy = actor; row.Reason = reason!.Trim(); row.DecidedAt = clock.GetUtcNow();
        Audit(actor, id, approve ? "Privacy.RestrictedErasure" : "Privacy.ErasureRejected");
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new("Saved", Receipt(row));
    }
    private sealed record Ticket(Guid Owner, Guid Session, Guid Document, long Expires);
    private IDataProtector Tickets => protector.CreateProtector("AlRabee.Privacy.CvTicket.v1");
    public async Task<string?> IssueCvTicketAsync(Guid actor, Guid session, Guid document, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Public(actor, session, ct) || !await db.PublicAccounts.AnyAsync(a => a.UserId == actor && a.Kind == "Candidate", ct) ||
            !await db.Documents.AnyAsync(d => d.Id == document && d.UserId == actor && db.Set<DocumentSecurityRecord>().Any(s => s.DocumentId == document && s.Status == "Clean"), ct)) return null;
        var ticket = Tickets.Protect(JsonSerializer.Serialize(new Ticket(actor, session, document, clock.GetUtcNow().AddMinutes(2).ToUnixTimeSeconds())));
        await tx.CommitAsync(ct); return ticket;
    }
    public async Task<CvDownload?> RedeemCvTicketAsync(Guid actor, Guid session, string ticket, CancellationToken ct)
    {
        if (ticket.Length > 4096) return null;
        Ticket? value;
        try { value = JsonSerializer.Deserialize<Ticket>(Tickets.Unprotect(ticket)); }
        catch (Exception e) when (e is CryptographicException or JsonException or FormatException) { return null; }
        if (value == null || value.Owner != actor || value.Session != session || value.Expires <= clock.GetUtcNow().ToUnixTimeSeconds()) return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Public(actor, session, ct) || value.Expires <= clock.GetUtcNow().ToUnixTimeSeconds()) return null;
        var file = await documents.DownloadAsync(actor, value.Document, ct); await tx.CommitAsync(ct); return file;
    }
    private void Audit(Guid actor, Guid target, string action) => db.AuditEvents.Add(new() { Id = Guid.NewGuid(), ActorUserId = actor, TargetId = target, Action = action, OccurredAt = clock.GetUtcNow() });
    private static PrivacyReceipt Receipt(ErasureRequestRecord r) => new(r.Id, r.Status, r.CreatedAt, r.Revision);
}
