using System.Security.Cryptography;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Authorization;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class StaffIdentityScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        var clock = new MutableClock();
        var protector = new EphemeralDataProtectionProvider();
        var passwords = new IdentityPasswordCredentialService();
        var dummy = new LoginTimingCredential(passwords);
        var seed = RandomNumberGenerator.GetBytes(20);
        var otherSeed = RandomNumberGenerator.GetBytes(20);
        const string password = "synthetic staff credential";
        const string email = "staff-owner@example.invalid";
        const string otherEmail = "staff-member@example.invalid";
        string Code(byte[] key) => TotpVerifier.Generate(key, clock.Now.ToUnixTimeSeconds() / 30);
        async Task<Guid> Provision(string address, byte[] key, StaffPermission[] grants)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new StaffProvisioning(db, passwords, protector, clock)
                .CreateAsync(address, "Synthetic Staff", password, key, Code(key), grants);
        }
        EfStaffAuthentication Auth(AlRabeeDbContext db) => new(db, passwords, dummy, protector, clock);
        async Task<AlRabee.Application.Authorization.StaffGrant?> Login(string address, string credential, string code)
        {
            await using var db = new AlRabeeDbContext(options);
            return await Auth(db).LoginAsync(address, credential, code);
        }
        async Task<AlRabee.Application.Authorization.StaffIdentity?> Authenticate(string? token)
        {
            await using var db = new AlRabeeDbContext(options);
            return await Auth(db).AuthenticateAsync(token);
        }
        var owner = await Provision(email, seed, [StaffPermission.ManageStaff, StaffPermission.PublishJob]);
        var target = await Provision(otherEmail, otherSeed, [StaffPermission.PublishJob]);
        Assert.Null(await Login(email, password, Code(seed))); // enrollment code already consumed
        clock.Now = clock.Now.AddSeconds(30);
        Assert.Null(await Login(email, "incorrect credential", Code(seed)));
        Assert.Null(await Login(email, password, "invalid"));
        Assert.Null(await Login("unknown-staff@example.invalid", password, Code(seed)));

        // Enrollment, account budgets and authentication use the same accepted email syntax.
        Assert.Null(await Login("\t" + email, password, Code(seed)));
        Assert.Null(await Login("invalid address", password, Code(seed)));
        var parallel = await Task.WhenAll(Login(" " + email.ToUpperInvariant() + " ", password, Code(seed)), Login(email, password, Code(seed)));
        var grant = Assert.Single(parallel, x => x is not null)!;
        Assert.Equal(owner, grant.Identity.UserId);
        Assert.Contains(StaffPermission.ManageStaff, grant.Identity.Permissions);
        Assert.Null(await Login(email, password, Code(seed)));
        Assert.Null(await Authenticate(new OpaqueSessionTokens().Issue().AccessToken));
        Assert.NotNull(await Authenticate(grant.AccessToken));
        var member = (await Login(otherEmail, password, Code(otherSeed)))!;
        await using var read = new AlRabeeDbContext(options);
        Assert.False(await read.PublicAccounts.AnyAsync(x => x.UserId == owner || x.UserId == target));
        Assert.NotEqual(Convert.ToBase64String(seed), (await read.StaffAccounts.AsNoTracking().SingleAsync(x => x.UserId == owner)).ProtectedTotpSeed);
        Assert.NotEqual(grant.AccessToken, (await read.StaffSessions.AsNoTracking().SingleAsync(x => x.Id == grant.Identity.SessionId)).Digest);
        var publicAuth = new PublicSessionService(new EfPublicSessionStore(read), passwords, new OpaqueSessionTokens(), dummy, clock);
        Assert.Null(await publicAuth.LoginAsync(email, password));
        Assert.Null(await publicAuth.AuthenticateAsync(grant.AccessToken));

        async Task<bool> Replace(Guid actor, Guid session, Guid targetId, StaffPermission[] permissions)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new EfStaffPermissionManagement(db, clock).ReplaceAsync(actor, session, targetId, permissions, default);
        }
        Assert.False(await Replace(owner, grant.Identity.SessionId, owner, []));
        Assert.False(await Replace(owner, grant.Identity.SessionId, target, [StaffPermission.ReadAudit]));
        Assert.False(await Replace(target, member.Identity.SessionId, owner, []));
        Assert.False(await Replace(owner, Guid.NewGuid(), target, []));
        var auditCount = await read.AuditEvents.CountAsync(a => a.TargetId == target && a.Action == "Staff.PermissionsReplaced");
        await StaffRevocationRace.VerifyAsync(options, owner, clock.Now,
            (context, auth, ct) => new EfStaffPermissionManagement(context, clock).ReplaceAsync(owner, auth, target, [], ct),
            result => Assert.False(result));
        Assert.Equal(auditCount, await read.AuditEvents.CountAsync(a => a.TargetId == target && a.Action == "Staff.PermissionsReplaced"));
        Assert.True(await read.StaffPermissions.AnyAsync(p => p.UserId == target && p.Permission == (int)StaffPermission.PublishJob));
        Assert.NotNull(await Authenticate(member.AccessToken));
        Assert.True(await Replace(owner, grant.Identity.SessionId, target, []));
        Assert.Null(await Authenticate(member.AccessToken));
        clock.Now = clock.Now.AddSeconds(30);
        var restricted = (await Login(otherEmail, password, Code(otherSeed)))!;
        Assert.Empty(restricted.Identity.Permissions);
        await using (var db = new AlRabeeDbContext(options))
            Assert.True(await new EfStaffPermissionManagement(db, clock).DisableAsync(owner, grant.Identity.SessionId, target, default));
        Assert.Null(await Authenticate(restricted.AccessToken));
        clock.Now = clock.Now.AddSeconds(30);
        Assert.Null(await Login(otherEmail, password, Code(otherSeed)));

        await using (var db = new AlRabeeDbContext(options))
            Assert.True(await Auth(db).LogoutAsync(grant.AccessToken));
        Assert.Null(await Authenticate(grant.AccessToken));
        var expiring = (await Login(email, password, Code(seed)))!;
        clock.Now = expiring.Identity.ExpiresAt;
        Assert.Null(await Authenticate(expiring.AccessToken));
        Assert.True(await read.AuditEvents.AnyAsync(x => x.Action == "Staff.PermissionsReplaced" && x.ActorUserId == owner && x.TargetId == target));
        Assert.True(await read.AuditEvents.AnyAsync(x => x.Action == "Staff.Disabled" && x.TargetId == target));
        Assert.True(await read.AuditEvents.AnyAsync(x => x.Action == "Staff.LoginMfa" && x.ActorUserId == owner));
        await new SessionRetentionService(read).PurgeExpiredAsync(clock.Now);
        Assert.False(await read.StaffSessions.AnyAsync(x => x.Id == expiring.Identity.SessionId));
    }

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
