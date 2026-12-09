using System.Data;
using AlRabee.Application.Metrics;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Jobs;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Metrics;

public sealed class EfRecruitmentDashboard(AlRabeeDbContext db, TimeProvider clock) : IRecruitmentDashboard
{
    // One repeatable-read snapshot for authorization, membership and every aggregate.
    // No candidate/application query is executed on the employer path.
    public async Task<EmployerDashboard?> EmployerAsync(Guid actor, Guid session, Guid? organization, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var now = clock.GetUtcNow();
        if (!await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) ||
            !await db.PublicAccounts.AnyAsync(p => p.UserId == actor && !p.Suspended && p.Kind == "Employer", ct) ||
            !await db.PublicSessions.AnyAsync(s => s.Id == session && s.UserId == actor && s.RevokedAt == null &&
                s.CreatedAt <= now && s.AccessExpiresAt > now && s.ExpiresAt > now, ct))
            return null;
        var memberships = db.Memberships.AsNoTracking().Where(m => m.UserId == actor);
        if (organization is { } org && !await memberships.AnyAsync(m => m.OrganizationId == org, ct)) return null;
        var requests = db.StaffingRequests.AsNoTracking().Where(r => memberships.Any(m => m.OrganizationId == r.OrganizationId));
        if (organization is { } selected) requests = requests.Where(r => r.OrganizationId == selected);
        var counts = await CountStaffing(requests, ct);
        await tx.CommitAsync(ct);
        return new(now, counts);
    }

    public async Task<StaffDashboard?> StaffAsync(Guid actor, Guid session, Guid? organization, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var now = clock.GetUtcNow();
        if (!await db.StaffAccounts.AnyAsync(s => s.UserId == actor && s.Enabled, ct) ||
            !await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) ||
            await db.PublicAccounts.AnyAsync(a => a.UserId == actor, ct) ||
            !await db.StaffSessions.AnyAsync(s => s.Id == session && s.UserId == actor && s.RevokedAt == null && s.CreatedAt <= now && s.ExpiresAt > now, ct))
            return null;
        // Combined dashboard requires every relevant permission, not a generic administrator role.
        var grants = await db.StaffPermissions.Where(p => p.UserId == actor).Select(p => p.Permission).ToListAsync(ct);
        if (!grants.Contains((int)StaffPermission.ReviewStaffing) ||
            !grants.Contains((int)StaffPermission.PublishJob) ||
            !grants.Contains((int)StaffPermission.ManageApplications) ||
            !grants.Contains((int)StaffPermission.CoordinateInterviews)) return null;
        var requests = db.StaffingRequests.AsNoTracking();
        var jobs = db.Jobs.AsNoTracking().Where(j => j.StaffingRequestId != null && j.CreatedByAdminId != null);
        var visible = PublicJobVisibility.At(db, now);
        if (organization is { } org)
        {
            requests = requests.Where(r => r.OrganizationId == org);
            jobs = jobs.Where(j => j.OrganizationId == org);
            visible = visible.Where(j => j.OrganizationId == org);
        }
        var applications = db.Applications.AsNoTracking().Where(a =>
            jobs.Any(j => j.Id == a.JobId && j.OrganizationId == a.OrganizationId) &&
            db.PublicAccounts.Any(p => p.UserId == a.CandidateId && p.Kind == "Candidate"));
        var staffing = await CountStaffing(requests, ct);
        var jobCounts = await jobs.GroupBy(j => j.Status).Select(g => new { Status = g.Key, Count = g.LongCount() }).ToDictionaryAsync(g => g.Status, g => g.Count, ct);
        var appCounts = await applications.GroupBy(a => a.Status).Select(g => new { Status = g.Key, Count = g.LongCount() }).ToDictionaryAsync(g => g.Status, g => g.Count, ct);
        var ads = new AdvertisementCounts(jobCounts.Values.Sum(), jobCounts.GetValueOrDefault("Draft"), jobCounts.GetValueOrDefault("Pending"),
            jobCounts.GetValueOrDefault("Published"), jobCounts.GetValueOrDefault("Closed"), jobCounts.GetValueOrDefault("Rejected"), await visible.LongCountAsync(ct));
        var apps = new ApplicationCounts(appCounts.Values.Sum(), appCounts.GetValueOrDefault("Submitted"), appCounts.GetValueOrDefault("Review"),
            appCounts.GetValueOrDefault("Interview"), appCounts.GetValueOrDefault("Accepted"), appCounts.GetValueOrDefault("Rejected"), appCounts.GetValueOrDefault("Withdrawn"));
        var interviewCounts = await db.Set<AlRabee.Infrastructure.Persistence.Records.Coordination.InterviewRecord>()
            .Where(i => applications.Any(a => a.Id == i.ApplicationId)).GroupBy(i => i.Status)
            .Select(g => new { Status = g.Key, Count = g.LongCount() }).ToDictionaryAsync(g => g.Status, g => g.Count, ct);
        var interviews = new InterviewCounts(interviewCounts.Values.Sum(), interviewCounts.GetValueOrDefault("Invited"), interviewCounts.GetValueOrDefault("Confirmed"), interviewCounts.GetValueOrDefault("Declined"), interviewCounts.GetValueOrDefault("Cancelled"), interviewCounts.GetValueOrDefault("Completed"));
        await tx.CommitAsync(ct);
        return new(now, staffing, ads, apps, interviews);
    }

    private static async Task<StaffingCounts> CountStaffing(IQueryable<StaffingRequestRecord> requests, CancellationToken ct)
    {
        var counts = await requests.GroupBy(r => r.Status).Select(g => new { Status = g.Key, Count = g.LongCount() }).ToDictionaryAsync(g => g.Status, g => g.Count, ct);
        return new(counts.Values.Sum(), counts.GetValueOrDefault("Submitted"), counts.GetValueOrDefault("UnderReview"),
            counts.GetValueOrDefault("NeedsInformation"), counts.GetValueOrDefault("Approved"), counts.GetValueOrDefault("Rejected"),
            counts.GetValueOrDefault("CancellationRequested"), counts.GetValueOrDefault("Cancelled"));
    }
}
