using System.Security.Cryptography;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Application.Organizations;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Organizations;
using AlRabee.Infrastructure.Authorization;
using AlRabee.Infrastructure.Directories;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Organizations;
using AlRabee.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

// Public company directory is opt-in and verified-only; the staff account directory requires current grants.
internal static class DirectoryScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        var clock = new MutableClock();
        var passwords = new IdentityPasswordCredentialService();
        var tokens = new EmailVerificationTokens(clock);
        var protection = new EphemeralDataProtectionProvider();
        const string password = "synthetic directory credential";
        async Task<Guid> Register(string address, string name, string kind)
        {
            await using var db = new AlRabeeDbContext(options);
            var result = await new RegistrationService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), passwords, tokens)
                .RegisterAsync(address, name, kind, password);
            Assert.True(await new ConfirmEmailService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), tokens, passwords, clock)
                .ConfirmAsync(result.Value.DeliveryToken!.Secret, password));
            return await db.Users.Where(u => u.NormalizedEmail == address.ToUpperInvariant()).Select(u => u.Id).SingleAsync();
        }
        var owner = await Register("dir-owner@example.invalid", "مالك الدليل", "Employer");
        var candidate = await Register("dir-candidate@example.invalid", "باحث الدليل", "Candidate");
        Guid Staff(string email, params StaffPermission[] grants)
        {
            using var db = new AlRabeeDbContext(options);
            var seed = RandomNumberGenerator.GetBytes(20);
            var id = new StaffProvisioning(db, passwords, protection, clock).CreateAsync(email, "Directory Staff", password, seed,
                TotpVerifier.Generate(seed, clock.Now.ToUnixTimeSeconds() / 30), grants).GetAwaiter().GetResult();
            clock.Now = clock.Now.AddSeconds(30);
            var grant = new EfStaffAuthentication(db, passwords, new LoginTimingCredential(passwords), protection, clock)
                .LoginAsync(email, password, TotpVerifier.Generate(seed, clock.Now.ToUnixTimeSeconds() / 30)).GetAwaiter().GetResult()!;
            sessions[id] = grant.Identity.SessionId;
            return id;
        }
        var reviewer = Staff("dir-reviewer@example.invalid", StaffPermission.ReviewOrganizations);
        var manager = Staff("dir-manager@example.invalid", StaffPermission.ManageUsers, StaffPermission.ManageStaff);

        var hidden = OrganizationDetails.Create("جهة غير معلنة", "hidden@example.invalid", "+967777000001", "عدن", null).Value;
        var listed = OrganizationDetails.Create("جهة معلنة", "listed@example.invalid", "+967777000002", "صنعاء", "https://listed.example.invalid",
            "تقنية المعلومات", "نطوّر منتجات رقمية.", publicListing: true).Value;
        Assert.True(OrganizationDetails.Create("x", "a@example.invalid", "+967777000003", "عدن", null, new string('س', 81)).IsFailure);
        Assert.True(OrganizationDetails.Create("x", "a@example.invalid", "+967777000003", "عدن", null, null, "\u0007").IsFailure);
        Assert.True(OrganizationDetails.Create("x", "a@example.invalid", "+967777000003", "عدن", null, null, "سطر\nثان").IsSuccess);

        async Task<OrganizationSnapshot> Create(OrganizationDetails details)
        {
            await using var db = new AlRabeeDbContext(options);
            return (await new EfOrganizations(db, clock).CreateAsync(owner, details, default)).Organization!;
        }
        async Task<OrganizationSnapshot> Verify(OrganizationSnapshot org)
        {
            await using var db = new AlRabeeDbContext(options);
            return (await new EfOrganizations(db, clock).ReviewAsync(reviewer, sessions[reviewer], org.Id, org.Version, "Verified", "Synthetic", default)).Organization!;
        }
        var first = await Verify(await Create(hidden));
        var second = await Create(listed);
        Assert.True(second.PublicListing);
        Assert.Equal("تقنية المعلومات", second.Sector);

        await using var read = new AlRabeeDbContext(options);
        var directory = new EfPublicOrganizationDirectory(read, clock);
        Assert.DoesNotContain((await directory.ListAsync(null, null, null, 50, default)).Items, o => o.Id == first.Id || o.Id == second.Id);
        Assert.Null(await directory.ReadAsync(second.Id, default));
        second = await Verify(second);
        var page = await directory.ListAsync("معلنة", null, null, 50, default);
        var row = Assert.Single(page.Items, o => o.Id == second.Id);
        Assert.Equal(0, row.OpenJobs);
        Assert.DoesNotContain(page.Items, o => o.Id == first.Id);
        Assert.DoesNotContain((await directory.ListAsync("%", null, null, 50, default)).Items, o => o.Id == second.Id);
        Assert.Single((await directory.ListAsync(null, "صنعاء", null, 50, default)).Items, o => o.Id == second.Id);
        var profile = (await directory.ReadAsync(second.Id, default))!;
        Assert.Equal("نطوّر منتجات رقمية.", profile.Summary);
        Assert.Null(await directory.ReadAsync(first.Id, default));
        var relisted = OrganizationDetails.Create(second.Name, second.ContactEmail!, second.ContactPhone!, "تعز", null, second.Sector, second.Summary, publicListing: true).Value;
        // Any employer change returns the organization to review and removes it from the directory until re-verified.
        await using (var db = new AlRabeeDbContext(options))
            Assert.Equal("Pending", (await new EfOrganizations(db, clock).UpdateAsync(owner, second.Id, second.Version, relisted, default)).Organization!.Status);
        Assert.Null(await directory.ReadAsync(second.Id, default));

        var admin = new EfAdministrationDirectory(read, clock);
        Assert.Null(await admin.ListAccountsAsync(reviewer, sessions[reviewer], null, null, null, null, 20, default));
        Assert.Null(await admin.ListAccountsAsync(owner, Guid.NewGuid(), null, null, null, null, 20, default));
        Assert.Null(await admin.ListAccountsAsync(manager, sessions[manager], null, "Staff", null, null, 20, default));
        var employers = (await admin.ListAccountsAsync(manager, sessions[manager], "dir-owner", "Employer", null, null, 20, default))!;
        var account = Assert.Single(employers.Items);
        Assert.Equal(owner, account.UserId);
        Assert.Equal("dir-owner@example.invalid", account.Email);
        Assert.Empty((await admin.ListAccountsAsync(manager, sessions[manager], "dir-owner", "Candidate", null, null, 20, default))!.Items);
        Assert.Single((await admin.ListAccountsAsync(manager, sessions[manager], candidate.ToString(), null, "Active", null, 20, default))!.Items);
        Assert.DoesNotContain((await admin.ListAccountsAsync(manager, sessions[manager], "dir-", null, null, null, 50, default))!.Items, a => a.UserId == manager);
        var detail = (await admin.ReadAccountAsync(manager, sessions[manager], owner, default))!;
        Assert.Equal(2, detail.Organizations.Count);
        Assert.All(detail.Organizations, o => Assert.Equal("Owner", o.Role));
        Assert.Null(await admin.ReadAccountAsync(manager, sessions[manager], reviewer, default));
        Assert.Null(await admin.ReadAccountAsync(reviewer, sessions[reviewer], owner, default));

        Assert.Null(await admin.ListStaffAsync(reviewer, sessions[reviewer], default));
        var staff = (await admin.ListStaffAsync(manager, sessions[manager], default))!;
        var self = Assert.Single(staff, s => s.UserId == manager);
        Assert.Equal(["ManageStaff", "ManageUsers"], self.Permissions);
        Assert.Contains(staff, s => s.UserId == reviewer && s.Permissions.SequenceEqual(["ReviewOrganizations"]));
        await read.StaffPermissions.Where(x => x.UserId == manager && x.Permission == (int)StaffPermission.ManageStaff).ExecuteDeleteAsync();
        Assert.Null(await admin.ListStaffAsync(manager, sessions[manager], default));
    }

    private static readonly Dictionary<Guid, Guid> sessions = [];

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
