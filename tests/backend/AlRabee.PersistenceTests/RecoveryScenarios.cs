using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Application.Identity.Recovery;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class RecoveryScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        var clock = new MutableClock();
        var passwords = new IdentityPasswordCredentialService();
        var emailTokens = new EmailVerificationTokens(clock);
        var tokens = new OpaqueSessionTokens();
        var dummy = new LoginTimingCredential(passwords);
        const string email = "recovery@example.invalid";
        const string original = "synthetic original credential";
        const string next = "synthetic replacement credential";
        await using var setup = new AlRabeeDbContext(options);
        var registration = await new RegistrationService(new EfRegistrationStore(setup), passwords, emailTokens)
            .RegisterAsync(email, "Recovery test", "Candidate", original);
        var verification = registration.Value.DeliveryToken!;
        Assert.True(await new ConfirmEmailService(new EfRegistrationStore(setup), emailTokens, passwords, clock)
            .ConfirmAsync(verification.Secret, original));

        async Task<SessionGrant?> Login(string password)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new PublicSessionService(new EfPublicSessionStore(db), passwords, tokens, dummy, clock)
                .LoginAsync(email, password);
        }

        async Task<bool> Complete(string? secret)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new PasswordRecoveryService(new EfPasswordRecoveryStore(db), emailTokens, passwords, new Sender(), clock)
                .CompleteAsync(secret, next);
        }

        async Task<Sender> Request(string address)
        {
            await using var db = new AlRabeeDbContext(options);
            var sender = new Sender();
            await new PasswordRecoveryService(new EfPasswordRecoveryStore(db), emailTokens, passwords, sender, clock).RequestAsync(address);
            return sender;
        }

        var left = (await Login(original))!;
        var right = (await Login(original))!;
        var unknown = await Request("not-registered@example.invalid");
        Assert.Null(unknown.Token);
        Assert.Null((await Request("invalid")).Token);
        Assert.False(await Complete(verification.Secret));

        var issued = (await Request(email.ToUpperInvariant())).Token!;
        Assert.Null((await Request(email)).Token);
        Assert.False(await Complete(issued.Digest));
        clock.Now = issued.IssuedAt.AddMinutes(2);
        var rotated = await Task.WhenAll(Request(email), Request(email));
        var replacement = Assert.Single(rotated, x => x.Token is not null).Token!;
        Assert.False(await Complete(issued.Secret));
        var reset = await Task.WhenAll(Complete(replacement.Secret), Complete(replacement.Secret));
        Assert.Single(reset, x => x);
        Assert.False(await Complete(replacement.Secret));
        Assert.Null(await Login(original));
        var fresh = (await Login(next))!;

        await using var read = new AlRabeeDbContext(options);
        var sessionService = new PublicSessionService(new EfPublicSessionStore(read), passwords, tokens, dummy, clock);
        Assert.Null(await sessionService.AuthenticateAsync(left.Secrets.AccessToken));
        Assert.Null(await sessionService.RefreshAsync(right.Secrets.RefreshToken));
        Assert.NotNull(await sessionService.AuthenticateAsync(fresh.Secrets.AccessToken));
        var management = new EfSessionManagement(read);
        Assert.Single(await management.ListAsync(fresh.Identity.UserId, clock.Now, default));
        Assert.Empty(await management.ListAsync(Guid.NewGuid(), clock.Now, default));
        Assert.False(await management.RevokeAsync(Guid.NewGuid(), fresh.Identity.SessionId, clock.Now, default));
        Assert.True(await management.RevokeAsync(fresh.Identity.UserId, fresh.Identity.SessionId, clock.Now, default));
        Assert.Null(await sessionService.AuthenticateAsync(fresh.Secrets.AccessToken));

        _ = await Login(next);
        _ = await Login(next);
        Assert.Equal(2, await management.RevokeAllAsync(fresh.Identity.UserId, clock.Now, default));
        Assert.Empty(await management.ListAsync(fresh.Identity.UserId, clock.Now, default));
        clock.Now = clock.Now.AddMinutes(2);
        var expiring = (await Request(email)).Token!;
        clock.Now = expiring.ExpiresAt;
        Assert.False(await Complete(expiring.Secret));

        // All expired family data is purged; live grants remain.
        clock.Now = clock.Now.AddDays(31);
        var live = (await Login(next))!;
        Assert.True(await new SessionRetentionService(read).PurgeExpiredAsync(clock.Now) > 0);
        Assert.NotNull(await sessionService.AuthenticateAsync(live.Secrets.AccessToken));
        Assert.False(await read.PublicSessions.AnyAsync(s => s.Id == left.Identity.SessionId));
        Assert.False(await read.RefreshGrants.AnyAsync(g => g.SessionId == left.Identity.SessionId));
        Assert.False(await read.PasswordRecoveries.AnyAsync(r => r.UserId == fresh.Identity.UserId));
    }

    private sealed class Sender : IPasswordRecoverySender
    {
        public IssuedVerificationToken? Token { get; private set; }
        public Task<bool> TrySendRecoveryAsync(string email, IssuedVerificationToken token, CancellationToken cancellationToken)
        {
            Token = token;
            return Task.FromResult(true);
        }
    }

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
