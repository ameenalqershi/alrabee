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
        const string finalPassword = "mailbox owner final phrase";
        const string address = "register@example.invalid";

        async Task<RegistrationOutcome> Register(string email, string kind)
        {
            await using var db = new AlRabeeDbContext(options);
            var service = new RegistrationService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), passwords, tokens);
            var result = await service.RegisterAsync(email, "أحمد", kind, password, phoneNumber: "+12025550100");
            Assert.True(result.IsSuccess);
            return result.Value;
        }

        async Task<bool> Confirm(string? secret)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new ConfirmEmailService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), tokens, passwords, clock).ConfirmAsync(secret, finalPassword);
        }

        var results = await Task.WhenAll(Register(address, "Candidate"), Register(address.ToUpperInvariant(), "Employer"));
        var issued = Assert.Single(results, x => x.DeliveryToken is not null).DeliveryToken!;
        Assert.Single(results, x => x.DeliveryToken is null);
        await using var read = new AlRabeeDbContext(options);
        var user = await read.Users.AsNoTracking().SingleAsync(x => x.NormalizedEmail == address.ToUpperInvariant());
        Assert.False(user.EmailConfirmed);
        Assert.Equal(CredentialVerification.Valid, passwords.Verify(password, user.PasswordHash!));
        Assert.NotEqual(password, user.PasswordHash);
        var account = await read.PublicAccounts.AsNoTracking().SingleAsync(x => x.UserId == user.Id);
        Assert.Contains(account.Kind, new[] { "Candidate", "Employer" });
        Assert.Equal("+12025550100", account.PhoneNumber);
        var verification = await read.EmailVerifications.AsNoTracking().SingleAsync(x => x.UserId == user.Id);
        Assert.Equal(issued.Digest, verification.Digest);
        Assert.NotEqual(issued.Secret, verification.Digest);
        Assert.Null(verification.ConsumedAt);
        Assert.False(await Confirm(issued.Digest));
        Assert.False(await Confirm("invalid"));
        Assert.False(await Confirm(null));

        var confirmed = await Task.WhenAll(Confirm(issued.Secret), Confirm(issued.Secret));
        Assert.Single(confirmed, x => x);
        Assert.False(await Confirm(issued.Secret));
        var confirmedUser = await read.Users.AsNoTracking().SingleAsync(x => x.Id == user.Id);
        Assert.True(confirmedUser.EmailConfirmed);
        Assert.Equal(CredentialVerification.Valid, passwords.Verify(finalPassword, confirmedUser.PasswordHash!));
        Assert.Equal(CredentialVerification.Invalid, passwords.Verify(password, confirmedUser.PasswordHash!));
        Assert.NotNull((await read.EmailVerifications.AsNoTracking().SingleAsync(x => x.UserId == user.Id)).ConsumedAt);

        async Task<VerificationDelivery?> Resend(string? email)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new ResendVerificationService(new EfRegistrationStore(db, IdentityMailTestKeys.Provider, clock), tokens).ResendAsync(email);
        }

        Assert.Null(await Resend(address));
        Assert.Null(await Resend("unknown@example.invalid"));
        Assert.Null(await Resend("invalid"));
        var original = (await Register("resend@example.invalid", "Candidate")).DeliveryToken!;
        Assert.Null(await Resend("resend@example.invalid"));
        clock.Now = original.IssuedAt.AddMinutes(2).AddMilliseconds(-1);
        Assert.Null(await Resend("resend@example.invalid"));
        clock.Now = original.IssuedAt.AddMinutes(2);
        var resends = await Task.WhenAll(Resend("resend@example.invalid"), Resend("RESEND@EXAMPLE.INVALID"));
        var replacement = Assert.Single(resends, x => x is not null)!;
        Assert.Single(resends, x => x is null);
        Assert.Equal("resend@example.invalid", replacement.Email);
        Assert.NotEqual(original.Digest, replacement.Token.Digest);
        Assert.False(await Confirm(original.Secret));
        Assert.True(await Confirm(replacement.Token.Secret));
        Assert.Null(await Resend("resend@example.invalid"));

        var race = (await Register("race@example.invalid", "Candidate")).DeliveryToken!;
        clock.Now = race.IssuedAt.AddMinutes(2);
        var confirmation = Confirm(race.Secret);
        var rotation = Resend("race@example.invalid");
        await Task.WhenAll(confirmation, rotation);
        var wasConfirmed = await confirmation;
        var rotated = await rotation;
        Assert.NotEqual(wasConfirmed, rotated is not null);
        if (rotated is not null)
            Assert.True(await Confirm(rotated.Token.Secret));

        var expiring = (await Register("expiry@example.invalid", "Employer")).DeliveryToken!;
        clock.Now = expiring.ExpiresAt;
        Assert.False(await Confirm(expiring.Secret));
        Assert.False((await read.Users.AsNoTracking().SingleAsync(x => x.NormalizedEmail == "EXPIRY@EXAMPLE.INVALID")).EmailConfirmed);
        var invalid = await new RegistrationService(new EfRegistrationStore(read, IdentityMailTestKeys.Provider, clock), passwords, tokens)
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
