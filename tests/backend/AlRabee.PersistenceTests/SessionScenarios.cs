using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Domain.Identity;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class SessionScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        var clock = new MutableClock();
        var credentials = new IdentityPasswordCredentialService();
        var dummy = new LoginTimingCredential(credentials);
        var tokens = new OpaqueSessionTokens();
        const string address = "session@example.invalid";
        const string provisional = "synthetic provisional phrase";
        const string password = "synthetic confirmed phrase";

        PublicSessionService Service(AlRabeeDbContext db) => new(new EfPublicSessionStore(db), credentials, tokens, dummy, clock);

        async Task<SessionGrant?> Login(string? email, string? secret)
        {
            await using var db = new AlRabeeDbContext(options);
            return await Service(db).LoginAsync(email, secret);
        }

        async Task<SessionGrant?> Refresh(string? token)
        {
            await using var db = new AlRabeeDbContext(options);
            return await Service(db).RefreshAsync(token);
        }

        async Task<SessionIdentity?> Authenticate(string? token)
        {
            await using var db = new AlRabeeDbContext(options);
            return await Service(db).AuthenticateAsync(token);
        }

        async Task<bool> Logout(string? token)
        {
            await using var db = new AlRabeeDbContext(options);
            return await Service(db).LogoutAsync(token);
        }

        await using var setup = new AlRabeeDbContext(options);
        var verificationTokens = new EmailVerificationTokens(clock);
        var registration = await new RegistrationService(new EfRegistrationStore(setup, IdentityMailTestKeys.Provider, clock), credentials, verificationTokens)
            .RegisterAsync(address, "Synthetic", "Employer", provisional);
        Assert.True(registration.IsSuccess);
        Assert.Null(await Login(address, provisional));
        Assert.Null(await Login("unknown@example.invalid", password));
        Assert.Null(await Login("invalid", password));
        Assert.Null(await Login(address, "short"));
        Assert.True(await new ConfirmEmailService(new EfRegistrationStore(setup, IdentityMailTestKeys.Provider, clock), verificationTokens, credentials, clock)
            .ConfirmAsync(registration.Value.DeliveryToken!.Secret, password));
        Assert.Null(await Login(address, provisional));

        var first = await Login(address.ToUpperInvariant(), password);
        Assert.NotNull(first);
        Assert.Equal("Employer", first.Identity.Kind);
        Assert.Equal(clock.Now.AddMinutes(10), first.Identity.AccessExpiresAt);
        Assert.Equal(clock.Now.AddDays(30), first.Identity.ExpiresAt);
        Assert.Equal(first.Identity, await Authenticate(first.Secrets.AccessToken));
        Assert.Null(await Authenticate(first.Secrets.RefreshToken));
        Assert.Null(await Authenticate(first.Secrets.AccessDigest));
        Assert.Null(await Refresh(first.Secrets.AccessToken));
        Assert.False(await Logout("invalid"));
        Assert.Null(await Authenticate(null));
        Assert.Null(await Refresh(null));

        var stored = await setup.PublicSessions.AsNoTracking().SingleAsync(x => x.Id == first.Identity.SessionId);
        Assert.Equal(first.Secrets.AccessDigest, stored.AccessDigest);
        Assert.NotEqual(first.Secrets.AccessToken, stored.AccessDigest);
        var refreshGrant = await setup.RefreshGrants.AsNoTracking().SingleAsync(x => x.SessionId == stored.Id);
        Assert.Equal(first.Secrets.RefreshDigest, refreshGrant.Digest);
        Assert.NotEqual(first.Secrets.RefreshToken, refreshGrant.Digest);

        clock.Now = first.Identity.AccessExpiresAt;
        Assert.Null(await Authenticate(first.Secrets.AccessToken));
        var next = await Refresh(first.Secrets.RefreshToken);
        Assert.NotNull(next);
        Assert.Equal(first.Identity.SessionId, next.Identity.SessionId);
        Assert.Equal(first.Identity.ExpiresAt, next.Identity.ExpiresAt);
        Assert.Null(await Authenticate(first.Secrets.AccessToken));
        Assert.NotNull(await Authenticate(next.Secrets.AccessToken));
        Assert.Null(await Refresh(first.Secrets.RefreshToken));
        Assert.Null(await Authenticate(next.Secrets.AccessToken));
        Assert.Null(await Refresh(next.Secrets.RefreshToken));

        var parallel = (await Login(address, password))!;
        var results = await Task.WhenAll(Refresh(parallel.Secrets.RefreshToken), Refresh(parallel.Secrets.RefreshToken));
        var winner = Assert.Single(results, x => x is not null)!;
        Assert.Single(results, x => x is null);
        Assert.Null(await Authenticate(winner.Secrets.AccessToken));
        Assert.Null(await Refresh(winner.Secrets.RefreshToken));

        var left = (await Login(address, password))!;
        var right = (await Login(address, password))!;
        Assert.True(await Logout(left.Secrets.AccessToken));
        Assert.False(await Logout(left.Secrets.AccessToken));
        Assert.Null(await Refresh(left.Secrets.RefreshToken));
        Assert.NotNull(await Authenticate(right.Secrets.AccessToken));
        clock.Now = right.Identity.ExpiresAt;
        Assert.Null(await Refresh(right.Secrets.RefreshToken));
        Assert.Null(await Authenticate(right.Secrets.AccessToken));

        // A valid account cannot gain staff access via its public role.
        var fresh = (await Login(address, password))!;
        Assert.Equal("Employer", fresh.Identity.Kind);
        await setup.Users.Where(x => x.Id == fresh.Identity.UserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailConfirmed, false));
        Assert.Null(await Authenticate(fresh.Secrets.AccessToken));
        Assert.Null(await Refresh(fresh.Secrets.RefreshToken));
    }

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
