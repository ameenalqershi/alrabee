using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AlRabee.Application.Applications;
using AlRabee.Application.Candidates;
using AlRabee.Application.Coordination;
using AlRabee.Application.Jobs;
using AlRabee.Application.Organizations;
using AlRabee.Application.Staffing;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Coordination;
using Microsoft.EntityFrameworkCore;
using static AlRabee.PersistenceTests.RecruitmentHttpFixture;

namespace AlRabee.PersistenceTests;

internal static class HttpRecruitmentScenarios
{
    public static async Task VerifyAsync(string connection, DbContextOptions<AlRabeeDbContext> options, Xunit.Abstractions.ITestOutputHelper output)
    {
        using var fixture = new RecruitmentHttpFixture(connection);
        using var employer = fixture.Client();
        using var candidate = fixture.Client();
        using var other = fixture.Client();
        using var staff = fixture.Client();
        using var visitor = fixture.Client();
        var employerId = await fixture.PublicLogin(employer, "qa03-employer@example.invalid", "Employer");
        var candidateId = await fixture.PublicLogin(candidate, "qa03-candidate@example.invalid", "Candidate");
        await fixture.PublicLogin(other, "qa03-other@example.invalid", "Candidate");
        var staffId = await fixture.StaffLogin(staff);
        const string reason = "Synthetic QA03 decision";
        var organization = await Post<OrganizationSnapshot>(employer, "/employer/organizations", new { name = "QA03 synthetic company", contactEmail = "qa03-employer@example.invalid", contactPhone = "+12025550101", city = "Aden" }, HttpStatusCode.Created);
        organization = await Post<OrganizationSnapshot>(staff, $"/staff/organizations/{organization.Id}/review", new { version = organization.Version, status = "Verified", reason });
        Assert.Equal("Verified", organization.Status);
        employer.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var payload = new { organizationId = organization.Id, details = new { title = "QA03 Engineer", headcount = 1, city = "Aden", employmentType = "FullTime", requirements = "Synthetic requirements", workMode = "Remote" } };
        var request = await Post<StaffingSnapshot>(employer, "/employer/staffing-requests", payload, HttpStatusCode.Created);
        Assert.Equal(request.Id, (await Post<StaffingSnapshot>(employer, "/employer/staffing-requests", payload)).Id);
        await Status(employer, "/employer/staffing-requests", new { organizationId = organization.Id, details = new { title = "Different QA03 role", headcount = 1, city = "Aden", employmentType = "FullTime", requirements = "Synthetic requirements", workMode = "Remote" } }, HttpStatusCode.Conflict);
        employer.DefaultRequestHeaders.Remove("Idempotency-Key");
        employer.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var rejected = await Post<StaffingSnapshot>(employer, "/employer/staffing-requests", payload, HttpStatusCode.Created);
        employer.DefaultRequestHeaders.Remove("Idempotency-Key");
        var rejectedPath = $"/staff/staffing-requests/{rejected.Id}/decisions";
        rejected = await Post<StaffingSnapshot>(staff, rejectedPath, new { revision = rejected.Revision, command = "BeginReview", reason });
        rejected = await Post<StaffingSnapshot>(staff, rejectedPath, new { revision = rejected.Revision, command = "Reject", reason });
        Assert.Equal("Rejected", rejected.Status);
        employer.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var cancelled = await Post<StaffingSnapshot>(employer, "/employer/staffing-requests", payload, HttpStatusCode.Created);
        employer.DefaultRequestHeaders.Remove("Idempotency-Key");
        cancelled = await Post<StaffingSnapshot>(employer, $"/employer/staffing-requests/{cancelled.Id}/actions", new { revision = cancelled.Revision, command = "RequestCancellation", reason });
        Assert.Equal("CancellationRequested", cancelled.Status);
        cancelled = await Post<StaffingSnapshot>(staff, $"/staff/staffing-requests/{cancelled.Id}/decisions", new { revision = cancelled.Revision, command = "Cancel", reason });
        Assert.Equal("Cancelled", cancelled.Status);
        var decisionPath = $"/staff/staffing-requests/{request.Id}/decisions";
        await Status(employer, decisionPath, new { revision = request.Revision, command = "Approve", reason }, HttpStatusCode.Unauthorized);
        request = await Post<StaffingSnapshot>(staff, decisionPath, new { revision = request.Revision, command = "BeginReview", reason });
        request = await Post<StaffingSnapshot>(staff, decisionPath, new { revision = request.Revision, command = "RequestInformation", reason });
        Assert.Equal("NeedsInformation", request.Status);
        request = await Post<StaffingSnapshot>(employer, $"/employer/staffing-requests/{request.Id}/actions", new { revision = request.Revision, command = "Clarify", reason, details = payload.details });
        request = await Post<StaffingSnapshot>(staff, decisionPath, new { revision = request.Revision, command = "BeginReview", reason });
        request = await Post<StaffingSnapshot>(staff, decisionPath, new { revision = request.Revision, command = "Approve", reason });
        Assert.Equal("Approved", request.Status);
        var job = await Post<JobSnapshot>(staff, "/staff/jobs", new { staffingRequestId = request.Id, reason, details = new { title = request.Title, description = "Synthetic job", city = "Aden", employmentType = "FullTime", workMode = "Remote" } }, HttpStatusCode.Created);
        await GetStatus(visitor, $"/jobs/{job.Id}", HttpStatusCode.NotFound);
        var publishPath = $"/staff/jobs/{job.Id}/decisions";
        await Status(employer, publishPath, new { revision = job.Revision, command = "Publish", reason }, HttpStatusCode.Forbidden);
        await Status(staff, publishPath, new { revision = job.Revision, command = "Publish", reason }, HttpStatusCode.Conflict);
        job = await Post<JobSnapshot>(staff, publishPath, new { revision = job.Revision, command = "SubmitForPublication", reason });
        job = await Post<JobSnapshot>(staff, publishPath, new { revision = job.Revision, command = "Publish", reason });
        Assert.Equal("Published", job.Status);
        Assert.Equal(staffId, job.PublishedByAdminId);
        await GetStatus(visitor, $"/jobs/{job.Id}", HttpStatusCode.OK);
        var pdf = "%PDF-1.7\n% synthetic QA03 CV\n%%EOF\n"u8.ToArray();
        using var upload = new ByteArrayContent(pdf);
        upload.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        upload.Headers.Add("X-File-Name", "qa03.pdf");
        using var uploaded = await candidate.PostAsync(Prefix + "/candidate/cvs", upload);
        Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
        var cv = (await uploaded.Content.ReadFromJsonAsync<CvMetadata>())!;
        Assert.Equal("Clean", cv.Status);
        Assert.Equal(pdf, await File.ReadAllBytesAsync(Path.Combine(fixture.StoragePath, CvStorage.Key(cv.Id))));
        await GetStatus(other, $"/candidate/cvs/{cv.Id}/download", HttpStatusCode.NotFound);
        var submissionPath = $"/candidate/jobs/{job.Id}/applications";
        var submission = new { documentId = cv.Id, coverLetter = "Synthetic QA03", consentVersion = "cv-sharing-v1" };
        await Status(other, submissionPath, submission, HttpStatusCode.NotFound);
        var simultaneous = await Task.WhenAll(candidate.PostAsJsonAsync(Prefix + submissionPath, submission), candidate.PostAsJsonAsync(Prefix + submissionPath, submission));
        SubmissionReceipt application;
        try
        {
            var created = Assert.Single(simultaneous, x => x.StatusCode == HttpStatusCode.Created);
            var repeated = Assert.Single(simultaneous, x => x.StatusCode == HttpStatusCode.OK);
            application = (await created.Content.ReadFromJsonAsync<SubmissionReceipt>())!;
            Assert.Equal(application.Id, (await repeated.Content.ReadFromJsonAsync<SubmissionReceipt>())!.Id);
        }
        finally { foreach (var response in simultaneous) response.Dispose(); }
        Assert.Equal(application.Id, (await Post<SubmissionReceipt>(candidate, submissionPath, submission)).Id);
        await GetStatus(other, $"/candidate/applications/{application.Id}", HttpStatusCode.NotFound);
        await GetStatus(employer, $"/staff/cvs/{cv.Id}/download", HttpStatusCode.Unauthorized);
        using (var download = await staff.GetAsync(Prefix + $"/staff/cvs/{cv.Id}/download"))
        {
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            Assert.Equal(pdf, await download.Content.ReadAsByteArrayAsync());
        }
        var applicationDecision = $"/staff/applications/{application.Id}/decisions";
        await Status(employer, applicationDecision, new { revision = 0, command = "BeginReview", reason }, HttpStatusCode.Unauthorized);
        var state = await Post<ApplicationState>(staff, applicationDecision, new { revision = 0, command = "BeginReview", reason });
        Assert.Equal("Review", state.Status);
        await Status(staff, applicationDecision, new { revision = 0, command = "Reject", reason }, HttpStatusCode.Conflict);
        using (var read = await candidate.GetAsync(Prefix + $"/candidate/applications/{application.Id}"))
        {
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            Assert.Equal(state.Status, (await read.Content.ReadFromJsonAsync<ApplicationState>())!.Status);
        }
        state = await Post<ApplicationState>(staff, applicationDecision, new { revision = state.Revision, command = "MarkInterview", reason });
        Assert.Equal("Interview", state.Status);
        var appointment = DateTimeOffset.UtcNow.AddDays(1).ToOffset(TimeSpan.FromHours(3));
        appointment = appointment.AddTicks(7 - appointment.Ticks % 10);
        var invitation = new InterviewInput(Guid.NewGuid(), appointment, 30, "Asia/Aden", "Remote", "Synthetic appointment");
        var interviewPath = $"/staff/applications/{application.Id}/interviews";
        var interview = await Post<InterviewItem>(staff, interviewPath, invitation, HttpStatusCode.Created);
        Assert.Equal("Invited", interview.Status);
        var replayed = await Post<InterviewItem>(staff, interviewPath, invitation);
        Assert.Equal(interview.Id, replayed.Id);
        Assert.Equal(interview.StartsAt, replayed.StartsAt);
        Assert.Equal(0, interview.StartsAt.Ticks % 10);
        await Status(staff, interviewPath, invitation with { StartsAt = invitation.StartsAt.AddTicks(10) }, HttpStatusCode.Conflict);
        var responsePath = $"/candidate/applications/{application.Id}/interviews/{interview.Id}/response";
        await Status(other, responsePath, new { revision = interview.Revision, command = "Confirm" }, HttpStatusCode.NotFound);
        interview = await Post<InterviewItem>(candidate, responsePath, new { revision = interview.Revision, command = "Confirm" });
        Assert.Equal("Confirmed", interview.Status);
        await GetStatus(employer, $"/staff/applications/{application.Id}/interviews", HttpStatusCode.Unauthorized);
        await using var db = new AlRabeeDbContext(options);
        Assert.Equal(1, await db.Applications.CountAsync(x => x.JobId == job.Id));
        Assert.True(await db.Applications.AnyAsync(x => x.Id == application.Id && x.CandidateId == candidateId && x.DocumentId == cv.Id && x.Status == "Interview"));
        Assert.True(await db.StaffingRequests.AnyAsync(x => x.Id == request.Id && x.SubmittedByUserId == employerId));
        Assert.True(await db.Jobs.AnyAsync(x => x.Id == job.Id && x.PublishedByAdminId == staffId));
        Assert.True(await db.Set<ApplicationCvSnapshotRecord>().AnyAsync(x => x.ApplicationId == application.Id && x.ConsentVersion == "cv-sharing-v1"));
        Assert.True(await db.Set<InterviewRecord>().AnyAsync(x => x.Id == interview.Id && x.ApplicationId == application.Id && x.Status == "Confirmed"));
        Assert.True(await db.StaffingRequests.AnyAsync(x => x.Id == rejected.Id && x.Status == "Rejected"));
        Assert.True(await db.StaffingRequests.AnyAsync(x => x.Id == cancelled.Id && x.Status == "Cancelled"));
        Assert.True(await db.AuditEvents.AnyAsync(x => x.TargetId == application.Id));
        output.WriteLine("QA03_HTTP_DB_JOURNEY passed: real bearer/MFA, central employer request/clarification/approval/rejection/cancellation/publication, private CV, ownership, concurrent replay, staff review/interview and durable PostgreSQL evidence; TestServer HTTPS scheme, synthetic scan result.");
    }
}
