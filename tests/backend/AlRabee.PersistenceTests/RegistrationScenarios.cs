using AlRabee.Application.Identity;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AlRabee.PersistenceTests;

internal static class RegistrationScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        var clock = new MutableClock();
        var passwords = new IdentityPasswordCredentialService();
        var tokens = new EmailVerificationTokens(clock);
        const string password = "synthetic phrase for test";
        const string address = "register@example.invalid";

        async Task<RegistrationOutcome> Register(string email, string kind)
        {
            await using var db = new AlRabeeDbContext(options);
            var service = new RegistrationService(new EfRegistrationStore(db), passwords, tokens);
            var result = await service.RegisterAsync(email, "أحمد", kind, password);
            Assert.True(result.IsSuccess);
            return result.Value;
        }

        async Task<bool> Confirm(string? secret)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new ConfirmEmailService(new EfRegistrationStore(db), tokens, clock).ConfirmAsync(secret);
        }

        var results = await Task.WhenAll(Register(address, "Candidate"), Register(address.ToUpperInvariant(), "Employer"));
        var issued = Assert.Single(results.Where(x => x.DeliveryToken is not null)).DeliveryToken!;
        Assert.Single(results.Where(x => x.DeliveryToken is null));
        await using var read = new AlRabeeDbContext(options);
        var user = await read.Users.AsNoTracking().SingleAsync(x => x.NormalizedEmail == address.ToUpperInvariant());
        Assert.False(user.EmailConfirmed);
        Assert.Equal(CredentialVerification.Valid, passwords.Verify(password, user.PasswordHash!));
        Assert.NotEqual(password, user.PasswordHash);
        var account = await read.PublicAccounts.AsNoTracking().SingleAsync(x => x.UserId == user.Id);
        Assert.Contains(account.Kind, new[] { "Candidate", "Employer" });
        var verification = await read.EmailVerifications.AsNoTracking().SingleAsync(x => x.UserId == user.Id);
        Assert.Equal(issued.Digest, verification.Digest);
        Assert.NotEqual(issued.Secret, verification.Digest);
        Assert.Null(verification.ConsumedAt);
        Assert.False(await Confirm(issued.Digest));
        Assert.False(await Confirm("invalid"));
        Assert.False(await Confirm(null));

        var confirmed = await Task.WhenAll(Confirm(issued.Secret), Confirm(issued.Secret));
        Assert.Single(confirmed.Where(x => x));
        Assert.False(await Confirm(issued.Secret));
        Assert.True((await read.Users.AsNoTracking().SingleAsync(x => x.Id == user.Id)).EmailConfirmed);
        Assert.NotNull((await read.EmailVerifications.AsNoTracking().SingleAsync(x => x.UserId == user.Id)).ConsumedAt);

        var expiring = (await Register("expiry@example.invalid", "Employer")).DeliveryToken!;
        clock.Now = expiring.ExpiresAt;
        Assert.False(await Confirm(expiring.Secret));
        Assert.False((await read.Users.AsNoTracking().SingleAsync(x => x.NormalizedEmail == "EXPIRY@EXAMPLE.INVALID")).EmailConfirmed);
        var invalid = await new RegistrationService(new EfRegistrationStore(read), passwords, tokens)
            .RegisterAsync("admin@example.invalid", "Admin", "PlatformAdmin", password);
        Assert.True(invalid.IsFailure);
        Assert.False(await read.Users.AnyAsync(x => x.NormalizedEmail == "ADMIN@EXAMPLE.INVALID"));

        // Database rejects privileged public kinds, even when bypassing application validation.
        // Use a fresh legacy user so the kind check is the only violated constraint.
        var legacyId = Guid.NewGuid();
        read.ChangeTracker.Clear();
        read.Users.Add(new UserRecord { Id = legacyId, NormalizedEmail = "LEGACY-IDENTITY@EXAMPLE.INVALID", DisplayName = "Legacy", CreatedAt = clock.Now });
        await read.SaveChangesAsync();
        read.PublicAccounts.Add(new PublicAccountRecord { UserId = legacyId, Email = "legacy-identity@example.invalid", Kind = "Admin" });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => read.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        read.ChangeTracker.Clear();
    }

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
