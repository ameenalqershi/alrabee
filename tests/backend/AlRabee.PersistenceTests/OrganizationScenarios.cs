using System.Security.Cryptography;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Application.Organizations;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Organizations;
using AlRabee.Infrastructure.Authorization;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Organizations;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class OrganizationScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        var clock = new MutableClock();
        var passwords = new IdentityPasswordCredentialService();
        var tokens = new EmailVerificationTokens(clock);
        var protection = new EphemeralDataProtectionProvider();
        const string password = "synthetic organization credential";
        async Task<Guid> Register(string address, string kind)
        {
            await using var db = new AlRabeeDbContext(options);
            var result = await new RegistrationService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), passwords, tokens)
                .RegisterAsync(address, "Synthetic", kind, password);
            Assert.True(await new ConfirmEmailService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), tokens, passwords, clock)
                .ConfirmAsync(result.Value.DeliveryToken!.Secret, password));
            return await db.Users.Where(u => u.NormalizedEmail == address.ToUpperInvariant()).Select(u => u.Id).SingleAsync();
        }
        var owner = await Register("org-owner@example.invalid", "Employer");
        var outsider = await Register("org-outsider@example.invalid", "Employer");
        var candidate = await Register("org-candidate@example.invalid", "Candidate");
        var details = OrganizationDetails.Create("شركة اختبار", "office@example.invalid", "+967777123456", "عدن", null).Value;
        async Task<OrganizationResult> Create(Guid id)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new EfOrganizations(db, clock).CreateAsync(id, details, default);
        }
        Assert.Equal(OrganizationOutcome.Forbidden, (await Create(candidate)).Outcome);
        var organization = (await Create(owner)).Organization!;
        Assert.Equal("Pending", organization.Status);
        Assert.Equal(1L, organization.Version);
        await using var read = new AlRabeeDbContext(options);
        var service = new EfOrganizations(read, clock);
        Assert.Equal(organization.Id, Assert.Single((await service.ListOwnedAsync(owner, default))!).Id);
        Assert.Empty((await service.ListOwnedAsync(outsider, default))!);
        Assert.Null(await service.ListOwnedAsync(candidate, default));
        Assert.Equal(OrganizationOutcome.NotFound, (await service.UpdateAsync(outsider, organization.Id, 1, details, default)).Outcome);
        Assert.Equal(OrganizationOutcome.Forbidden, (await service.ReviewAsync(owner, Guid.NewGuid(), organization.Id, 1, "Verified", "Synthetic", default)).Outcome);

        var seed = RandomNumberGenerator.GetBytes(20);
        var staff = await new StaffProvisioning(read, passwords, protection, clock).CreateAsync(
            "org-staff@example.invalid", "Synthetic Staff", password, seed,
            TotpVerifier.Generate(seed, clock.Now.ToUnixTimeSeconds() / 30), [StaffPermission.ReviewOrganizations]);
        clock.Now = clock.Now.AddSeconds(30);
        var grant = (await new EfStaffAuthentication(read, passwords, new LoginTimingCredential(passwords), protection, clock)
            .LoginAsync("org-staff@example.invalid", password, TotpVerifier.Generate(seed, clock.Now.ToUnixTimeSeconds() / 30)))!;
        Assert.Null(await service.ListForReviewAsync(owner, grant.Identity.SessionId, null, default));
        Assert.Contains((await service.ListForReviewAsync(staff, grant.Identity.SessionId, null, default))!, o => o.Id == organization.Id);
        var after = (await service.ListForReviewAsync(staff, grant.Identity.SessionId, organization.Id, default))!;
        Assert.DoesNotContain(after, o => o.Id == organization.Id);

        async Task<OrganizationResult> Review(long version, string status)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new EfOrganizations(db, clock).ReviewAsync(staff, grant.Identity.SessionId, organization.Id, version, status, "Synthetic review", default);
        }
        var changed = OrganizationDetails.Create("شركة اختبار", "office@example.invalid", "+967777123457", "عدن", null).Value;
        async Task<OrganizationResult> Update(long version, OrganizationDetails? values = null)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new EfOrganizations(db, clock).UpdateAsync(owner, organization.Id, version, values ?? changed, default);
        }
        var race = await Task.WhenAll(Review(1, "Verified"), Review(1, "Verified"));
        Assert.Single(race, x => x.Outcome == OrganizationOutcome.Saved);
        Assert.Single(race, x => x.Outcome == OrganizationOutcome.Conflict);
        // Saving unchanged details keeps the verification; only a real change sends the organization back to review.
        var untouched = await Update(2, details);
        Assert.Equal(OrganizationOutcome.Saved, untouched.Outcome);
        Assert.Equal(("Verified", 2L), (untouched.Organization!.Status, untouched.Organization.Version));
        Assert.Equal("Pending", (await Update(2)).Organization!.Status);
        Assert.Equal(OrganizationOutcome.Conflict, (await Update(2)).Outcome);
        Assert.Equal("Suspended", (await Review(3, "Suspended")).Organization!.Status);
        Assert.Equal(OrganizationOutcome.Conflict, (await Update(4)).Outcome);
        var gate = new EfResourceAccessReader(read);
        Assert.False((await gate.ReadOrganizationAsync(owner, organization.Id, default))!.Value.VerifiedOrganizationMembership);
        Assert.Equal(OrganizationOutcome.Conflict, (await Review(4, "Verified")).Outcome);
        Assert.Equal("Pending", (await Review(4, "Pending")).Organization!.Status);
        Assert.True((await gate.ReadOrganizationAsync(owner, organization.Id, default))!.Value.VerifiedOrganizationMembership);
        Assert.Equal("Verified", (await Review(5, "Verified")).Organization!.Status);
        Assert.Equal(5, await read.Set<OrganizationReviewRecord>().CountAsync(x => x.OrganizationId == organization.Id));
        Assert.True(await read.AuditEvents.AnyAsync(x => x.OrganizationId == organization.Id && x.ActorUserId == staff && x.Action == "Organization.Reviewed"));

        var auditCount = await read.AuditEvents.CountAsync(x => x.TargetId == organization.Id);
        await StaffRevocationRace.VerifyAsync(options, staff, clock.Now,
            (context, auth, ct) => new EfOrganizations(context, clock).ReviewAsync(staff, auth, organization.Id, 6, "Suspended", "Synthetic", ct),
            result => Assert.Equal(OrganizationOutcome.Forbidden, result.Outcome));
        await StaffRevocationRace.VerifyAsync(options, staff, clock.Now,
            (context, auth, ct) => new EfOrganizations(context, clock).ListForReviewAsync(staff, auth, null, ct), result => Assert.Null(result));
        Assert.Equal(auditCount, await read.AuditEvents.CountAsync(x => x.TargetId == organization.Id));
        await read.StaffPermissions.Where(x => x.UserId == staff).ExecuteDeleteAsync();
        Assert.Equal(OrganizationOutcome.Forbidden, (await Review(6, "Suspended")).Outcome);
        Assert.Null(await service.ListForReviewAsync(staff, grant.Identity.SessionId, null, default));
        for (var i = 1; i < 10; i++) Assert.Equal(OrganizationOutcome.Saved, (await Create(owner)).Outcome);
        Assert.Equal(OrganizationOutcome.Quota, (await Create(owner)).Outcome);
    }

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
