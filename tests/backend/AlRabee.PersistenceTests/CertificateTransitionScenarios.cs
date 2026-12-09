using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Recovery;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Authorization;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AlRabee.PersistenceTests;

internal static class CertificateTransitionScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Xunit.Abstractions.ITestOutputHelper output)
    {
        // No operator credentials or live key material: all identities and certificates are disposable.
        var root = Directory.CreateTempSubdirectory("alrabee-cert-db-");
        try
        {
            var ring = root.CreateSubdirectory("ring");
            var recovered = root.CreateSubdirectory("recovered");
            var passphrase = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            var credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            var firstPath = Path.Combine(root.FullName, "first.pfx");
            var secondPath = Path.Combine(root.FullName, "second.pfx");
            using var first = CreateCertificate(firstPath, passphrase);
            using var second = CreateCertificate(secondPath, passphrase);
            using var factory = new WebApplicationFactory<Program>();
            var wall = DateTimeOffset.UtcNow;
            var clock = new ScenarioClock();
            var passwords = new IdentityPasswordCredentialService();
            var dummy = new LoginTimingCredential(passwords);
            var tokens = new EmailVerificationTokens(clock);
            var sender = new Sender();
            WebApplicationFactory<Program> Host(DirectoryInfo directory, string active, string additional = "") =>
                factory.WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Development");
                    builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["WebSessions:KeyRingDirectory"] = directory.FullName,
                        ["WebSessions:KeyEncryptionCertificatePath"] = active,
                        ["WebSessions:KeyEncryptionCertificatePassword"] = passphrase,
                        ["WebSessions:KeyDecryptionCertificatePath"] = additional,
                        ["WebSessions:KeyDecryptionCertificatePassword"] = additional.Length == 0 ? "" : passphrase
                    }));
                });
            void Rotate(X509Certificate2 active, DateTimeOffset activation)
            {
                var services = new ServiceCollection();
                services.AddLogging();
                services.AddDataProtection().PersistKeysToFileSystem(ring).SetApplicationName("AlRabee.WebSessions.v1")
                    .ProtectKeysWithCertificate(active).UnprotectKeysWithAnyCertificate(first, second);
                using var provider = services.BuildServiceProvider();
                provider.GetRequiredService<IKeyManager>().CreateNewKey(activation, wall.AddDays(90));
            }
            IDataProtectionProvider Protection(WebApplicationFactory<Program> host) => host.Services.GetRequiredService<IDataProtectionProvider>();
            async Task<(Guid Id, byte[] Seed, string Email)> Staff(IDataProtectionProvider protection, string email)
            {
                var seed = RandomNumberGenerator.GetBytes(20);
                await using var db = new AlRabeeDbContext(options);
                var id = await new StaffProvisioning(db, passwords, protection, clock).CreateAsync(email, "Synthetic transition staff", credential, seed, Code(seed), [StaffPermission.PublishJob]);
                return (id, seed, email);
            }
            string Code(byte[] seed) => TotpVerifier.Generate(seed, clock.Now.ToUnixTimeSeconds() / 30);
            async Task<IssuedVerificationToken> Register(IDataProtectionProvider protection, string email)
            {
                await using var db = new AlRabeeDbContext(options);
                var result = await new RegistrationService(new EfRegistrationStore(db, protection, clock), passwords, tokens).RegisterAsync(email, "Synthetic transition mail", "Candidate", credential);
                Assert.True(result.IsSuccess);
                return Assert.IsType<IssuedVerificationToken>(result.Value.DeliveryToken);
            }
            async Task<Guid?> Login(IDataProtectionProvider protection, (Guid Id, byte[] Seed, string Email) staff)
            {
                await using var db = new AlRabeeDbContext(options);
                var grant = await new EfStaffAuthentication(db, passwords, dummy, protection, clock).LoginAsync(staff.Email, credential, Code(staff.Seed));
                return grant?.Identity.UserId;
            }
            Rotate(first, wall.AddDays(-1));
            (Guid Id, byte[] Seed, string Email) oldStaff, newStaff;
            IssuedVerificationToken oldMail, newMail;
            using (var before = Host(ring, firstPath))
            {
                oldStaff = await Staff(Protection(before), "qa04-transition-old-staff@example.invalid");
                oldMail = await Register(Protection(before), "qa04-transition-old-mail@example.invalid");
            }
            clock.Now = clock.Now.AddSeconds(30);
            Rotate(second, wall.AddMinutes(-1));
            using (var switched = Host(ring, secondPath, firstPath))
            {
                Assert.Equal(oldStaff.Id, await Login(Protection(switched), oldStaff));
                newStaff = await Staff(Protection(switched), "qa04-transition-new-staff@example.invalid");
                newMail = await Register(Protection(switched), "qa04-transition-new-mail@example.invalid");
            }
            clock.Now = clock.Now.AddSeconds(30);
            // A host missing a certificate may auto-generate replacement keys. Negative
            // controls must never write to the valid shared ring used by the restore drill.
            var oldOnlyRing = root.CreateSubdirectory("old-only");
            var newOnlyRing = root.CreateSubdirectory("new-only");
            foreach (var file in ring.GetFiles("key-*.xml"))
            {
                file.CopyTo(Path.Combine(oldOnlyRing.FullName, file.Name));
                file.CopyTo(Path.Combine(newOnlyRing.FullName, file.Name));
            }
            using (var oldOnly = Host(oldOnlyRing, firstPath)) Assert.Null(await Login(Protection(oldOnly), newStaff));
            using (var newOnly = Host(newOnlyRing, secondPath)) Assert.Null(await Login(Protection(newOnly), oldStaff));
            using (var prepared = Host(ring, firstPath, secondPath)) Assert.Equal(newStaff.Id, await Login(Protection(prepared), newStaff));
            // Restore both encrypted data-key generations and the two password-protected certificates.
            var keyFiles = ring.GetFiles("key-*.xml");
            Assert.Equal(2, keyFiles.Length);
            foreach (var file in keyFiles) file.CopyTo(Path.Combine(recovered.FullName, file.Name));
            var restoredFirst = Path.Combine(recovered.FullName, "first.pfx");
            var restoredSecond = Path.Combine(recovered.FullName, "second.pfx");
            File.Copy(firstPath, restoredFirst);
            File.Copy(secondPath, restoredSecond);
            ring.Delete(true);
            File.Delete(firstPath);
            File.Delete(secondPath);
            clock.Now = clock.Now.AddSeconds(30);
            using (var after = Host(recovered, restoredSecond, restoredFirst))
            {
                var protection = Protection(after);
                Assert.Equal(oldStaff.Id, await Login(protection, oldStaff));
                Assert.Equal(newStaff.Id, await Login(protection, newStaff));
                async Task<bool> Dispatch()
                {
                    await using var db = new AlRabeeDbContext(options);
                    return await new IdentityMailDispatcher(db, protection, tokens, sender, sender, clock, NullLogger<IdentityMailDispatcher>.Instance).DispatchOneAsync(false);
                }
                Assert.True(await Dispatch());
                Assert.True(await Dispatch());
                Assert.Equal(new[] { oldMail.Digest, newMail.Digest }, sender.Digests);
                await using var db = new AlRabeeDbContext(options);
                var confirmation = new ConfirmEmailService(new EfRegistrationStore(db, protection, clock), tokens, passwords, clock);
                Assert.True(await confirmation.ConfirmAsync(oldMail.Secret, credential));
                Assert.True(await confirmation.ConfirmAsync(newMail.Secret, credential));
            }
            CryptographicOperations.ZeroMemory(oldStaff.Seed);
            CryptographicOperations.ZeroMemory(newStaff.Seed);
            output.WriteLine("QA04_CERTIFICATE_DB_TRANSITION passed: configured host, two certificate generations, actual persisted staff MFA and mail, single-certificate denial, restored key ring and certificates. Synthetic isolated PostgreSQL; no actual SMTP or external custody.");
        }
        finally { root.Delete(true); }
    }

    private static X509Certificate2 CreateCertificate(string path, string passphrase)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Synthetic QA04 transition", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(2));
        File.WriteAllBytes(path, cert.Export(X509ContentType.Pfx, passphrase));
        return cert;
    }
    private sealed class ScenarioClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2025, 1, 2, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class Sender : IVerificationEmailSender, IPasswordRecoverySender
    {
        public List<string> Digests { get; } = [];
        public Task<bool> TrySendAsync(string email, IssuedVerificationToken token, CancellationToken ct = default)
        {
            Digests.Add(token.Digest);
            return Task.FromResult(true);
        }
        public Task<bool> TrySendRecoveryAsync(string email, IssuedVerificationToken token, CancellationToken ct = default) => throw new InvalidOperationException("Unexpected recovery delivery in transition fixture.");
    }
}
