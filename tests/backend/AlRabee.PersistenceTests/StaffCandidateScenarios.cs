using AlRabee.Application.Applications;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Applications;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using Microsoft.EntityFrameworkCore;
namespace AlRabee.PersistenceTests;

internal static class StaffCandidateScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, CvStorage storage,
        Guid application, Guid staff, Guid staffSession, Guid candidate, Guid candidateSession, Guid employer, Guid employerSession, DateTimeOffset now)
    {
        await using var db = new AlRabeeDbContext(options);
        var job = await db.Applications.Where(a => a.Id == application).Select(a => a.JobId).SingleAsync();
        var clock = new FixedClock(now);
        var svc = new EfStaffCandidates(db, storage, clock);
        Assert.Null(await svc.ListAsync(employer, employerSession, job, null, null, null, 20, default));
        Assert.Null(await svc.ListAsync(candidate, candidateSession, job, null, null, null, 20, default));
        Assert.Null(await svc.ListAsync(staff, Guid.NewGuid(), job, null, null, null, 20, default));
        Assert.Null(await svc.ListAsync(staff, staffSession, job, "Unknown", null, null, 20, default));
        Assert.Null(await svc.ListAsync(staff, staffSession, job, null, now, null, 20, default));
        var list = (await svc.ListAsync(staff, staffSession, job, "Review", null, null, 1, default))!;
        Assert.Equal(application, Assert.Single(list.Items).ApplicationId);
        Assert.Equal(candidate, list.Items[0].CandidateId);
        Assert.Empty((await svc.ListAsync(staff, staffSession, job, "Rejected", null, null, 20, default))!.Items);
        var wrong = Guid.NewGuid();
        Assert.Null(await svc.ReadAsync(staff, staffSession, wrong, application, default));
        var detail = await svc.ReadAsync(staff, staffSession, job, application, default);
        Assert.True(detail!.HasConsentedCv);
        Assert.Equal("خطاب", detail.CoverLetter);
        Assert.Null(await svc.DownloadAsync(staff, staffSession, job, application, default));
        db.StaffPermissions.Add(new StaffPermissionRecord { UserId = staff, Permission = (int)StaffPermission.ReadCandidateDocuments });
        await db.SaveChangesAsync();
        Assert.Null(await svc.DownloadAsync(staff, staffSession, wrong, application, default));
        Assert.Null(await svc.DownloadAsync(employer, employerSession, job, application, default));
        var cv = await svc.DownloadAsync(staff, staffSession, job, application, default);
        Assert.Equal("synthetic.pdf", cv!.Name);
        Assert.StartsWith("%PDF-", System.Text.Encoding.UTF8.GetString(cv.Content));
        var snap = await db.Set<ApplicationCvSnapshotRecord>().AsNoTracking().SingleAsync(s => s.ApplicationId == application);
        await db.Set<ApplicationCvSnapshotRecord>().Where(s => s.ApplicationId == application).ExecuteUpdateAsync(x => x.SetProperty(s => s.Digest, new string('A', 64)));
        Assert.Null(await svc.DownloadAsync(staff, staffSession, job, application, default));
        await db.Set<ApplicationCvSnapshotRecord>().Where(s => s.ApplicationId == application).ExecuteUpdateAsync(x => x.SetProperty(s => s.Digest, snap.Digest));
        var id = Guid.NewGuid();
        Assert.Equal(EvaluationOutcome.Forbidden, (await svc.EvaluateAsync(employer, employerSession, job, application, id, 1, "note", default)).Outcome);
        Assert.Equal(EvaluationOutcome.NotFound, (await svc.EvaluateAsync(staff, staffSession, wrong, application, id, 1, "note", default)).Outcome);
        Assert.Equal(EvaluationOutcome.Conflict, (await svc.EvaluateAsync(staff, staffSession, job, application, id, 0, "note", default)).Outcome);
        async Task<EvaluationResult> Evaluate()
        {
            await using var context = new AlRabeeDbContext(options);
            return await new EfStaffCandidates(context, storage, clock).EvaluateAsync(staff, staffSession, job, application, id, 1, "Job-related evidence", default);
        }
        var results = await Task.WhenAll(Evaluate(), Evaluate());
        Assert.All(results, x => Assert.Equal(EvaluationOutcome.Saved, x.Outcome));
        Assert.Equal(results[0].Evaluation, results[1].Evaluation);
        Assert.Equal(EvaluationOutcome.Conflict, (await svc.EvaluateAsync(staff, staffSession, job, application, id, 1, "changed", default)).Outcome);
        Assert.Single((await svc.EvaluationsAsync(staff, staffSession, job, application, default))!);
        Assert.Null(await svc.EvaluationsAsync(candidate, candidateSession, job, application, default));
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.TargetId == application && x.Action == "Application.Evaluated"));
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.TargetId == application && x.Action == "Application.CvDownloaded"));
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.TargetId == application && x.Action == "Application.CandidateRead"));
        await db.StaffPermissions.Where(x => x.UserId == staff && x.Permission == (int)StaffPermission.ReadCandidateDocuments).ExecuteDeleteAsync();
        Assert.Null(await svc.DownloadAsync(staff, staffSession, job, application, default));
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
}
