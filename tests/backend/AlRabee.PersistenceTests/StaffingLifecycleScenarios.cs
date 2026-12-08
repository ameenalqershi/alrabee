using System.Security.Cryptography;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Application.Staffing;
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
            var result = await new RegistrationService(new EfRegistrationStore(db), passwords, tokens)
                .RegisterAsync(email, "Synthetic", kind, password);
            Assert.True(await new ConfirmEmailService(new EfRegistrationStore(db), tokens, passwords, clock)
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
        var amended = StaffingDetails.Create("مطور", 4, "عدن", "FullTime", "Clarified requirements").Value;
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
        Assert.Equal("UnderReview", (await Change(staff, session, 3, StaffingCommand.BeginReview)).Request!.Status);
        Assert.Equal("Approved", (await Change(staff, session, 4, StaffingCommand.Approve)).Request!.Status);
        Assert.False(await read.Jobs.AnyAsync(x => x.StaffingRequestId == id));
        Assert.Equal("CancellationRequested", (await Change(employer, null, 5, StaffingCommand.RequestCancellation)).Request!.Status);

        var job = new JobRecord { Id = Guid.NewGuid(), OrganizationId = org, StaffingRequestId = id, CreatedByAdminId = staff,
            Title = "Synthetic draft", Description = "Synthetic", City = "عدن", EmploymentType = "FullTime", Status = "Draft", CreatedAt = clock.Now };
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

        await read.Organizations.Where(x => x.Id == org).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Suspended"));
        Assert.Equal(StaffingOutcome.Forbidden, (await Submit(employer, "request-2", details)).Outcome);
        Assert.NotNull(await service.ReadAsync(employer, null, id, default));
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
