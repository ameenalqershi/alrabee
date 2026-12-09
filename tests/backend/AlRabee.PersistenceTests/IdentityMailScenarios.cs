using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Recovery;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AlRabee.PersistenceTests;

internal static class IdentityMailScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        // All keys and addresses are synthetic. A second provider reads the same disposable directory.
        var directory = Directory.CreateTempSubdirectory("alrabee-mail-keys-");
        try
        {
            var clock = new MutableClock();
            var tokens = new EmailVerificationTokens(clock);
            var passwords = new IdentityPasswordCredentialService();
            var keyRing = DataProtectionProvider.Create(directory, x => x.SetApplicationName("mail-synthetic-test"));
            var restarted = DataProtectionProvider.Create(directory, x => x.SetApplicationName("mail-synthetic-test"));
            const string email = "mail-outbox@example.invalid";
            const string password = "synthetic mailbox phrase";
            var sender = new Sender();
            async Task<bool> Dispatch(bool recovery, IDataProtectionProvider keys)
            {
                await using var db = new AlRabeeDbContext(options);
                return await new IdentityMailDispatcher(db, keys, tokens, sender, sender, clock,
                    NullLogger<IdentityMailDispatcher>.Instance).DispatchOneAsync(recovery);
            }
            async Task<IssuedVerificationToken?> Register()
            {
                await using var db = new AlRabeeDbContext(options);
                var outcome = await new RegistrationService(new EfRegistrationStore(db, keyRing, clock), passwords, tokens)
                    .RegisterAsync(email, "Synthetic mail", "Candidate", password);
                return outcome.Value.DeliveryToken;
            }
            async Task<IssuedVerificationToken?> Recovery()
            {
                await using var db = new AlRabeeDbContext(options);
                var result = await new PasswordRecoveryService(new EfPasswordRecoveryStore(db, keyRing, clock), tokens, passwords, clock).RequestAsync(email);
                return result?.Token;
            }
            var original = (await Register())!;
            Assert.Null(await Register());
            await using var read = new AlRabeeDbContext(options);
            var user = await read.Users.Where(x => x.NormalizedEmail == email.ToUpperInvariant()).Select(x => x.Id).SingleAsync();
            var pending = await read.EmailVerifications.AsNoTracking().SingleAsync(x => x.UserId == user);
            Assert.Equal(original.Digest, pending.Digest);
            Assert.NotNull(pending.PendingMail);
            Assert.DoesNotContain(original.Secret, pending.PendingMail!);
            Assert.Equal(0, sender.Calls);
            // A missing key does not send, consume or drop the pending token.
            Assert.True(await Dispatch(false, new EphemeralDataProtectionProvider()));
            Assert.Equal(0, sender.Calls);
            Assert.False(await Dispatch(false, restarted));
            clock.Now = clock.Now.AddSeconds(30);
            sender.Accept = false;
            Assert.True(await Dispatch(false, restarted));
            Assert.Equal(1, sender.Calls);
            pending = await read.EmailVerifications.AsNoTracking().SingleAsync(x => x.UserId == user);
            Assert.Equal(2, pending.MailAttempts);
            Assert.Equal(clock.Now.AddSeconds(60), pending.MailNextAttemptAt);
            Assert.Equal(original.Secret, sender.Token!.Secret);
            Assert.Equal(email, sender.Email);
            clock.Now = clock.Now.AddSeconds(60);
            sender.Accept = true;
            sender.Entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            sender.Release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var first = Dispatch(false, restarted);
            try
            {
                await sender.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
                Assert.False(await Dispatch(false, restarted).WaitAsync(TimeSpan.FromSeconds(10)));
            }
            finally { sender.Release.TrySetResult(); }
            Assert.True(await first);
            sender.Entered = null; sender.Release = null;
            Assert.Equal(2, sender.Calls);
            pending = await read.EmailVerifications.AsNoTracking().SingleAsync(x => x.UserId == user);
            Assert.Null(pending.PendingMail);
            Assert.Null(pending.MailNextAttemptAt);
            Assert.False(await Dispatch(false, restarted));
            await using (var confirm = new AlRabeeDbContext(options))
                Assert.True(await new ConfirmEmailService(new EfRegistrationStore(confirm, keyRing, clock), tokens, passwords, clock).ConfirmAsync(original.Secret, password));
            var priorRecovery = (await Recovery())!;
            Assert.Null(await Recovery());
            var recoveryRow = await read.PasswordRecoveries.AsNoTracking().SingleAsync(x => x.UserId == user);
            Assert.NotNull(recoveryRow.PendingMail);
            Assert.DoesNotContain(priorRecovery.Secret, recoveryRow.PendingMail!);
            sender.Accept = false;
            Assert.True(await Dispatch(true, restarted));
            clock.Now = clock.Now.AddMinutes(2);
            var rotated = (await Recovery())!;
            Assert.NotEqual(priorRecovery.Digest, rotated.Digest);
            sender.Accept = true;
            Assert.True(await Dispatch(true, restarted));
            Assert.Equal(rotated.Secret, sender.Token!.Secret);
            Assert.True(sender.Recovery);
            Assert.False(await Dispatch(true, restarted));
            clock.Now = clock.Now.AddMinutes(2);
            var consumed = (await Recovery())!;
            await using (var reset = new AlRabeeDbContext(options))
                Assert.True(await new PasswordRecoveryService(new EfPasswordRecoveryStore(reset, keyRing, clock), tokens, passwords, clock)
                    .CompleteAsync(consumed.Secret, password));
            Assert.False(await Dispatch(true, restarted));
            Assert.Null((await read.PasswordRecoveries.AsNoTracking().SingleAsync(x => x.UserId == user)).PendingMail);
            clock.Now = clock.Now.AddMinutes(2);
            var expired = (await Recovery())!;
            clock.Now = expired.ExpiresAt;
            var calls = sender.Calls;
            Assert.True(await Dispatch(true, restarted));
            Assert.Equal(calls, sender.Calls);
            Assert.Null((await read.PasswordRecoveries.AsNoTracking().SingleAsync(x => x.UserId == user)).PendingMail);
        }
        finally { directory.Delete(true); }
    }

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Sender : IVerificationEmailSender, IPasswordRecoverySender
    {
        public int Calls { get; private set; }
        public bool Accept { get; set; }
        public bool Recovery { get; private set; }
        public string? Email { get; private set; }
        public IssuedVerificationToken? Token { get; private set; }
        public TaskCompletionSource? Entered { get; set; }
        public TaskCompletionSource? Release { get; set; }
        public Task<bool> TrySendAsync(string email, IssuedVerificationToken token, CancellationToken ct = default) => Send(email, token, false, ct);
        public Task<bool> TrySendRecoveryAsync(string email, IssuedVerificationToken token, CancellationToken ct) => Send(email, token, true, ct);
        private async Task<bool> Send(string email, IssuedVerificationToken token, bool recovery, CancellationToken ct)
        {
            Calls++; Email = email; Token = token; Recovery = recovery;
            Entered?.TrySetResult();
            if (Release is not null) await Release.Task.WaitAsync(ct);
            return Accept;
        }
    }
}
