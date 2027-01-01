using System.Security.Cryptography;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Application.Staffing;
using AlRabee.Application.Jobs;
using AlRabee.Domain.Jobs;
using AlRabee.Infrastructure.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Organizations;
using AlRabee.Domain.Staffing;
using AlRabee.Infrastructure.Authorization;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Organizations;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using AlRabee.Infrastructure.Staffing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class StaffingLifecycleScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        var clock = new MutableClock();
        var passwords = new IdentityPasswordCredentialService();
        var tokens = new EmailVerificationTokens(clock);
        var protector = new EphemeralDataProtectionProvider();
        const string password = "synthetic staffing credential";
        async Task<Guid> Register(string email, string kind)
        {
            await using var db = new AlRabeeDbContext(options);
            var result = await new RegistrationService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), passwords, tokens)
                .RegisterAsync(email, "Synthetic", kind, password);
            Assert.True(await new ConfirmEmailService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), tokens, passwords, clock)
                .ConfirmAsync(result.Value.DeliveryToken!.Secret, password));
            return await db.Users.Where(u => u.NormalizedEmail == email.ToUpperInvariant()).Select(u => u.Id).SingleAsync();
        }

        var employer = await Register("staffing-owner@example.invalid", "Employer");
        var outsider = await Register("staffing-other@example.invalid", "Employer");
        var candidate = await Register("staffing-candidate@example.invalid", "Candidate");
        await using var read = new AlRabeeDbContext(options);
        var orgDetails = OrganizationDetails.Create("Synthetic organization", "office@example.invalid", "+967777123456", "عدن", null).Value;
        var org = (await new EfOrganizations(read, clock).CreateAsync(employer, orgDetails, default)).Organization!.Id;
        var seed = RandomNumberGenerator.GetBytes(20);
        var staff = await new StaffProvisioning(read, passwords, protector, clock).CreateAsync(
            "staffing-reviewer@example.invalid", "Synthetic Staff", password, seed,
            TotpVerifier.Generate(seed, clock.Now.ToUnixTimeSeconds() / 30), [StaffPermission.ReviewStaffing]);
        clock.Now = clock.Now.AddSeconds(30);
        var grant = (await new EfStaffAuthentication(read, passwords, new LoginTimingCredential(passwords), protector, clock)
            .LoginAsync("staffing-reviewer@example.invalid", password, TotpVerifier.Generate(seed, clock.Now.ToUnixTimeSeconds() / 30)))!;
        var session = grant.Identity.SessionId;
        var details = StaffingDetails.Create("مطور", 3, "عدن", "FullTime", "Synthetic requirements").Value;
        var amended = StaffingDetails.Create("مطور", 4, "عدن", "FullTime", "Clarified requirements", "Hybrid").Value;
        async Task<StaffingResult> Submit(Guid actor, string key, StaffingDetails data)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new EfStaffingRequests(db, clock).SubmitAsync(actor, org, key, data, default);
        }
        Assert.Equal(StaffingOutcome.Forbidden, (await Submit(candidate, "candidate", details)).Outcome);
        Assert.Equal(StaffingOutcome.NotFound, (await Submit(outsider, "outsider", details)).Outcome);
        Assert.Equal(StaffingOutcome.Invalid, (await Submit(employer, "invalid key", details)).Outcome);
        var concurrent = await Task.WhenAll(Submit(employer, "request-1", details), Submit(employer, "request-1", details));
        Assert.Single(concurrent, x => x.Outcome == StaffingOutcome.Saved);
        Assert.Single(concurrent, x => x.Outcome == StaffingOutcome.Replayed);
        var id = concurrent[0].Request!.Id;
        Assert.Equal(id, concurrent[1].Request!.Id);
        Assert.Equal(StaffingOutcome.Conflict, (await Submit(employer, "request-1", amended)).Outcome);
        var modeOnly = StaffingDetails.Create(details.Title, details.Headcount, details.City, details.EmploymentType, details.Requirements, "Remote").Value;
        Assert.Equal(StaffingOutcome.Conflict, (await Submit(employer, "request-1", modeOnly)).Outcome);
        var oldFingerprint = Convert.ToHexString(SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { details.Title, details.Headcount, details.City, details.EmploymentType, details.Requirements })));
        Assert.Equal(oldFingerprint, await read.Set<StaffingSubmissionRecord>().Where(x => x.StaffingRequestId == id).Select(x => x.Fingerprint).SingleAsync());

        Assert.Single(await read.StaffingRequests.Where(x => x.OrganizationId == org).ToListAsync());
        var service = new EfStaffingRequests(read, clock);
        Assert.Null(await service.ReadAsync(outsider, null, id, default));
        Assert.Empty((await service.ListAsync(outsider, null, org, null, default))!);
        Assert.Null(await service.ListAsync(candidate, null, org, null, default));
        Assert.Single((await service.ListAsync(employer, null, org, null, default))!);
        Assert.Empty((await service.ListAsync(employer, null, org, id, default))!);
        Assert.Null(await service.HistoryAsync(employer, session, id, default));
        Assert.Null(await service.ReadAsync(staff, Guid.NewGuid(), id, default));

        async Task<StaffingResult> Change(Guid actor, Guid? staffSession, long revision, StaffingCommand command, StaffingDetails? update = null)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new EfStaffingRequests(db, clock).ChangeAsync(actor, staffSession, id, revision, command, "Synthetic reason", update, default);
        }
        Assert.Equal(StaffingOutcome.Conflict, (await Change(employer, null, 0, StaffingCommand.Approve)).Outcome);
        Assert.Equal(StaffingOutcome.NotFound, (await Change(outsider, null, 0, StaffingCommand.RequestCancellation)).Outcome);
        var race = await Task.WhenAll(Change(staff, session, 0, StaffingCommand.BeginReview), Change(staff, session, 0, StaffingCommand.BeginReview));
        Assert.Single(race, x => x.Outcome == StaffingOutcome.Saved);
        Assert.Single(race, x => x.Outcome == StaffingOutcome.Conflict);
        var information = await Change(staff, session, 1, StaffingCommand.RequestInformation);
        Assert.Equal("NeedsInformation", information.Request!.Status);
        Assert.Equal("Synthetic reason", (await service.ReadAsync(employer, null, id, default))!.ClarificationMessage);
        Assert.Equal("Submitted", (await Change(employer, null, 2, StaffingCommand.Clarify, amended)).Request!.Status);
        Assert.Equal(4, (await service.ReadAsync(employer, null, id, default))!.Headcount);
        Assert.Equal("Hybrid", (await service.ReadAsync(employer, null, id, default))!.WorkMode);
        Assert.Equal("UnderReview", (await Change(staff, session, 3, StaffingCommand.BeginReview)).Request!.Status);
        Assert.Equal("Approved", (await Change(staff, session, 4, StaffingCommand.Approve)).Request!.Status);
        Assert.False(await read.Jobs.AnyAsync(x => x.StaffingRequestId == id));
        Assert.Equal("CancellationRequested", (await Change(employer, null, 5, StaffingCommand.RequestCancellation)).Request!.Status);

        var job = new JobRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = org,
            StaffingRequestId = id,
            CreatedByAdminId = staff,
            Title = "Synthetic draft",
            Description = "Synthetic",
            City = "عدن",
            EmploymentType = "FullTime",
            Status = "Draft",
            CreatedAt = clock.Now
        };
        read.Jobs.Add(job);
        await read.SaveChangesAsync();
        Assert.Equal(StaffingOutcome.Conflict, (await Change(staff, session, 6, StaffingCommand.Cancel)).Outcome);
        Assert.Equal("Draft", await read.Jobs.AsNoTracking().Where(x => x.Id == job.Id).Select(x => x.Status).SingleAsync());
        await read.Jobs.Where(x => x.Id == job.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Closed"));
        Assert.Equal("Cancelled", (await Change(staff, session, 6, StaffingCommand.Cancel)).Request!.Status);
        Assert.Equal(StaffingOutcome.Conflict, (await Change(staff, session, 7, StaffingCommand.BeginReview)).Outcome);
        var history = (await service.HistoryAsync(staff, session, id, default))!;
        Assert.Equal(7, history.Count);
        Assert.Equal(2, history.Count(x => x.ActorKind == "Employer"));
        Assert.Equal(5, history.Count(x => x.ActorKind == "Staff"));
        Assert.Equal(2, await read.Set<StaffingEmployerActionRecord>().CountAsync(x => x.StaffingRequestId == id));
        Assert.Equal(5, await read.StaffingDecisions.CountAsync(x => x.StaffingRequestId == id));
        Assert.Equal(8, await read.AuditEvents.CountAsync(x => x.TargetId == id && x.OrganizationId == org));
        Assert.Equal(id, (await Submit(employer, "request-1", details)).Request!.Id);
        Assert.Equal("Cancelled", (await Submit(employer, "request-1", details)).Request!.Status);

        // Separate approved request for the actual job management service.
        var newRequest = (await Submit(employer, "job-origin", details)).Request!;
        async Task<StaffingResult> OriginChange(long revision, StaffingCommand command)
        {
            await using var context = new AlRabeeDbContext(options);
            return await new EfStaffingRequests(context, clock).ChangeAsync(staff, session, newRequest.Id, revision, command,
                "Synthetic review", null, default);
        }
        var jobDetails = JobDetails.Create("مطور", "Synthetic description", "عدن", "FullTime", clock.Now.AddDays(5), clock.Now, "تقنية", 3, "Remote").Value;
        async Task<JobResult> CreateJob(Guid actor, Guid currentSession)
        {
            await using var context = new AlRabeeDbContext(options);
            return await new EfStaffJobs(context, clock).CreateAsync(actor, currentSession, newRequest.Id, jobDetails, "Synthetic preparation", default);
        }
        Assert.Equal(JobOutcome.Forbidden, (await CreateJob(employer, session)).Outcome);
        Assert.Equal(JobOutcome.Forbidden, (await CreateJob(staff, session)).Outcome);
        read.StaffPermissions.AddRange(new[] { StaffPermission.PrepareJob, StaffPermission.PublishJob, StaffPermission.EditJob, StaffPermission.CloseJob }
            .Select(p => new StaffPermissionRecord { UserId = staff, Permission = (int)p }));
        await read.SaveChangesAsync();
        Assert.Equal(JobOutcome.Conflict, (await CreateJob(staff, session)).Outcome);
        Assert.Equal("UnderReview", (await OriginChange(0, StaffingCommand.BeginReview)).Request!.Status);
        Assert.Equal("Approved", (await OriginChange(1, StaffingCommand.Approve)).Request!.Status);
        Assert.False(await read.Jobs.AnyAsync(j => j.StaffingRequestId == newRequest.Id));
        Assert.Equal(JobOutcome.Conflict, (await CreateJob(staff, session)).Outcome); // Pending organization
        await read.Organizations.Where(x => x.Id == org).ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, "Verified"));
        var createRace = await Task.WhenAll(CreateJob(staff, session), CreateJob(staff, session));
        var draft = Assert.Single(createRace, x => x.Outcome == JobOutcome.Saved).Job!;
        Assert.Single(createRace, x => x.Outcome == JobOutcome.Conflict);
        Assert.Equal("Draft", draft.Status);
        Assert.Equal(staff, draft.CreatedByAdminId);
        Assert.Equal("تقنية", draft.Category);
        Assert.Equal(3, draft.MinimumExperienceYears);
        Assert.Equal("Remote", draft.WorkMode);
        Assert.Null(draft.PublishedAt);
        async Task<JobResult> Decide(Guid actor, long revision, JobCommand command)
        {
            await using var context = new AlRabeeDbContext(options);
            return await new EfStaffJobs(context, clock).ChangeAsync(actor, session, draft.Id, revision, command, "Synthetic decision", default);
        }
        Assert.Equal(JobOutcome.Forbidden, (await Decide(employer, 0, JobCommand.Publish)).Outcome);
        Assert.Equal(JobOutcome.Conflict, (await Decide(staff, 0, JobCommand.Publish)).Outcome);
        Assert.Equal("Pending", (await Decide(staff, 0, JobCommand.SubmitForPublication)).Job!.Status);
        var publishRace = await Task.WhenAll(Decide(staff, 1, JobCommand.Publish), Decide(staff, 1, JobCommand.Publish));
        var published = Assert.Single(publishRace, x => x.Outcome == JobOutcome.Saved).Job!;
        Assert.Single(publishRace, x => x.Outcome == JobOutcome.Conflict);
        Assert.Equal("Published", published.Status);
        Assert.Equal(staff, published.PublishedByAdminId);
        Assert.NotNull(published.PublishedAt);
        Assert.Equal("Remote", published.WorkMode);
        await using (var edit = new AlRabeeDbContext(options))
        {
            var jobs = new EfStaffJobs(edit, clock);
            Assert.Equal(JobOutcome.Conflict, (await jobs.EditAsync(staff, session, draft.Id, 1, jobDetails, "Stale", default)).Outcome);
        }
        await using (var edit = new AlRabeeDbContext(options))
        {
            var revisedDetails = JobDetails.Create("مطور", "Synthetic description", "عدن", "FullTime", clock.Now.AddDays(5), clock.Now, "هندسة", 5, "Hybrid").Value;
            var edited = await new EfStaffJobs(edit, clock).EditAsync(staff, session, draft.Id, 2, revisedDetails, "Edited", default);
            Assert.Equal(JobOutcome.Saved, edited.Outcome);
            Assert.Equal("هندسة", edited.Job!.Category);
            Assert.Equal(5, edited.Job.MinimumExperienceYears);
            Assert.Equal("Hybrid", edited.Job.WorkMode);
        }
        await read.Organizations.Where(x => x.Id == org).ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, "Suspended"));
        Assert.Equal("Closed", (await Decide(staff, 3, JobCommand.Close)).Job!.Status);
        Assert.Equal(JobOutcome.Conflict, (await Decide(staff, 4, JobCommand.Publish)).Outcome);
        var jobService = new EfStaffJobs(read, clock);
        Assert.Null(await jobService.ReadAsync(employer, session, draft.Id, default));
        Assert.Equal(5, (await jobService.HistoryAsync(staff, session, draft.Id, default))!.Count);
        Assert.Equal(5, await read.AuditEvents.CountAsync(a => a.TargetId == draft.Id && a.Action.StartsWith("Job.")));
        Assert.Contains((await jobService.ListAsync(staff, session, null, default))!, j => j.Id == draft.Id);
        await StaffRevocationRace.VerifyAsync(options, staff, clock.Now,
            (context, auth, ct) => new EfStaffJobs(context, clock).ChangeAsync(staff, auth, draft.Id, 4, JobCommand.Close, "Synthetic", ct),
            result => Assert.Equal(JobOutcome.Forbidden, result.Outcome));
        await StaffRevocationRace.VerifyAsync(options, staff, clock.Now,
            (context, auth, ct) => new EfStaffJobs(context, clock).HistoryAsync(staff, auth, draft.Id, ct), result => Assert.Null(result));
        Assert.Equal(5, await read.AuditEvents.CountAsync(a => a.TargetId == draft.Id && a.Action.StartsWith("Job.")));
        await read.StaffPermissions.Where(x => x.UserId == staff && x.Permission == (int)StaffPermission.CloseJob).ExecuteDeleteAsync();
        Assert.Equal(JobOutcome.Forbidden, (await Decide(staff, 4, JobCommand.Close)).Outcome);
        // Managing applications includes reading their advertisement, but never changing it.
        var grants = await read.StaffPermissions.AsNoTracking().Where(x => x.UserId == staff).ToListAsync();
        await read.StaffPermissions.Where(x => x.UserId == staff).ExecuteDeleteAsync();
        Assert.Null(await jobService.ReadAsync(staff, session, draft.Id, default));
        await using (var granting = new AlRabeeDbContext(options))
        {
            granting.StaffPermissions.Add(new StaffPermissionRecord { UserId = staff, Permission = (int)StaffPermission.ManageApplications });
            await granting.SaveChangesAsync();
            Assert.NotNull(await jobService.ReadAsync(staff, session, draft.Id, default));
            Assert.Equal(JobOutcome.Forbidden, (await Decide(staff, 4, JobCommand.Close)).Outcome);
            await granting.StaffPermissions.Where(x => x.UserId == staff).ExecuteDeleteAsync();
            granting.ChangeTracker.Clear();
            granting.StaffPermissions.AddRange(grants);
            await granting.SaveChangesAsync();
        }

        await read.Organizations.Where(x => x.Id == org).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Suspended"));
        Assert.Equal(StaffingOutcome.Forbidden, (await Submit(employer, "request-2", details)).Outcome);
        Assert.NotNull(await service.ReadAsync(employer, null, id, default));
        // A logout committed while a staffing mutation is waiting must win.
        var auditCount = await read.AuditEvents.CountAsync(x => x.TargetId == id);
        await using (var blocker = new AlRabeeDbContext(options))
        await using (var reader = new AlRabeeDbContext(options))
        await using (var revocation = await blocker.Database.BeginTransactionAsync())
        {
            await blocker.StaffSessions.Where(x => x.Id == session).ExecuteUpdateAsync(x => x.SetProperty(v => v.RevokedAt, clock.Now));
            await reader.Database.OpenConnectionAsync();
            var pid = await reader.Database.SqlQueryRaw<int>("SELECT pg_backend_pid() AS \"Value\"").SingleAsync();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var pending = new EfStaffingRequests(reader, clock).ChangeAsync(staff, session, id, 7, StaffingCommand.BeginReview, "Synthetic reason", null, deadline.Token);
            try
            {
                var blocked = false;
                while (!pending.IsCompleted && !deadline.IsCancellationRequested)
                {
                    blocked = await read.Database.SqlQuery<int>($"SELECT cardinality(pg_blocking_pids({pid})) AS \"Value\"").SingleAsync(deadline.Token) > 0;
                    if (blocked) break;
                    await Task.Delay(25, deadline.Token);
                }
                Assert.True(blocked, "Staffing mutation did not serialize with session revocation.");
                await revocation.CommitAsync();
                Assert.Equal(StaffingOutcome.Forbidden, (await pending).Outcome);
            }
            finally
            {
                if (!pending.IsCompleted)
                {
                    await revocation.DisposeAsync();
                    deadline.Cancel();
                    try { await pending; } catch (OperationCanceledException) { }
                }
            }
        }
        Assert.Equal(auditCount, await read.AuditEvents.CountAsync(x => x.TargetId == id));
        Assert.Null(await service.ReadAsync(staff, session, id, default));
        Assert.Null(await service.HistoryAsync(staff, session, id, default));
        Assert.Null(await service.ListAsync(staff, session, null, null, default));
        await read.StaffPermissions.Where(x => x.UserId == staff).ExecuteDeleteAsync();
        Assert.Null(await service.ListAsync(staff, session, null, null, default));
        Assert.Equal(StaffingOutcome.Forbidden, (await Change(staff, session, 7, StaffingCommand.BeginReview)).Outcome);
    }

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
