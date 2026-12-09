using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Authorization;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AlRabee.PersistenceTests;

internal static class ProtectedKeyRestoreScenarios
{
    private const string ApplicationName = "AlRabee.WebSessions.v1";

    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Xunit.Abstractions.ITestOutputHelper output)
    {
        // Disposable synthetic fixtures only. The key archive and certificate are kept
        // separate, as they must be restored together but protected independently.
        var root = Directory.CreateTempSubdirectory("alrabee-key-restore-");
        try
        {
            var live = root.CreateSubdirectory("live");
            var archive = root.CreateSubdirectory("archive");
            var restored = root.CreateSubdirectory("restored");
            var newOnly = root.CreateSubdirectory("new-only");
            using var certificate = Certificate();
            using var wrongCertificate = Certificate();
            var clock = new SyntheticClock();
            var passwords = new IdentityPasswordCredentialService();
            var dummy = new LoginTimingCredential(passwords);
            var tokens = new EmailVerificationTokens(clock);
            var credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            var seed = RandomNumberGenerator.GetBytes(20);
            const string staffEmail = "qa04-key-staff@example.invalid";
            const string publicEmail = "qa04-key-mail@example.invalid";
            string Code() => TotpVerifier.Generate(seed, clock.GetUtcNow().ToUnixTimeSeconds() / 30);
            var now = DateTimeOffset.UtcNow;
            Guid oldKey;
            Guid staff;
            IssuedVerificationToken pending;
            string oldProbe;
            using (var original = Provider(live, certificate))
            {
                oldKey = original.GetRequiredService<IKeyManager>().CreateNewKey(now.AddDays(-1), now.AddDays(30)).KeyId;
                var protection = original.GetRequiredService<IDataProtectionProvider>();
                oldProbe = protection.CreateProtector("QA04.synthetic-probe").Protect("old synthetic payload");
                await using var db = new AlRabeeDbContext(options);
                staff = await new StaffProvisioning(db, passwords, protection, clock).CreateAsync(staffEmail, "Synthetic key restore staff", credential, seed, Code(), [StaffPermission.PublishJob]);
                var result = await new RegistrationService(new EfRegistrationStore(db, protection, clock), passwords, tokens).RegisterAsync(publicEmail, "Synthetic key restore mail", "Candidate", credential);
                Assert.True(result.IsSuccess);
                pending = Assert.IsType<IssuedVerificationToken>(result.Value.DeliveryToken);
            }
            var oldFile = Assert.Single(live.GetFiles("key-*.xml"));
            Assert.Contains(oldKey.ToString(), oldFile.Name);
            AssertEncrypted(oldFile);
            oldFile.CopyTo(Path.Combine(archive.FullName, oldFile.Name));
            Guid rotatedKey;
            using (var rotation = Provider(live, certificate))
                rotatedKey = rotation.GetRequiredService<IKeyManager>().CreateNewKey(now.AddMinutes(-1), now.AddDays(90)).KeyId;
            Assert.NotEqual(oldKey, rotatedKey);
            string newProbe;
            using (var rotated = Provider(live, certificate))
            {
                var probe = rotated.GetRequiredService<IDataProtectionProvider>().CreateProtector("QA04.synthetic-probe");
                Assert.Equal("old synthetic payload", probe.Unprotect(oldProbe));
                newProbe = probe.Protect("new synthetic payload");
            }
            var rotatedFile = Assert.Single(live.GetFiles($"key-{rotatedKey}.xml"));
            AssertEncrypted(rotatedFile);
            rotatedFile.CopyTo(Path.Combine(newOnly.FullName, rotatedFile.Name));
            using (var onlyNew = Provider(newOnly, certificate))
            {
                var probe = onlyNew.GetRequiredService<IDataProtectionProvider>().CreateProtector("QA04.synthetic-probe");
                Assert.Equal("new synthetic payload", probe.Unprotect(newProbe));
                Assert.Throws<CryptographicException>(() => probe.Unprotect(oldProbe));
            }
            // Refresh the archive after rotation; restore to a different directory, not the live ring.
            rotatedFile.CopyTo(Path.Combine(archive.FullName, rotatedFile.Name));
            foreach (var file in archive.GetFiles()) file.CopyTo(Path.Combine(restored.FullName, file.Name));
            live.Delete(true);
            using var wrong = Provider(restored, wrongCertificate);
            using var recovered = Provider(restored, certificate);
            var wrongProtection = wrong.GetRequiredService<IDataProtectionProvider>();
            var restoredProtection = recovered.GetRequiredService<IDataProtectionProvider>();
            Assert.Throws<CryptographicException>(() => wrongProtection.CreateProtector("QA04.synthetic-probe").Unprotect(oldProbe));
            var restoredProbe = restoredProtection.CreateProtector("QA04.synthetic-probe");
            Assert.Equal("old synthetic payload", restoredProbe.Unprotect(oldProbe));
            Assert.Equal("new synthetic payload", restoredProbe.Unprotect(newProbe));
            clock.Now = clock.Now.AddSeconds(30);
            await using (var db = new AlRabeeDbContext(options))
                Assert.Null(await new EfStaffAuthentication(db, passwords, dummy, wrongProtection, clock).LoginAsync(staffEmail, credential, Code()));
            await using (var db = new AlRabeeDbContext(options))
            {
                var grant = await new EfStaffAuthentication(db, passwords, dummy, restoredProtection, clock).LoginAsync(staffEmail, credential, Code());
                Assert.NotNull(grant);
                Assert.Equal(staff, grant.Identity.UserId);
            }
            var sender = new SyntheticSender();
            async Task<bool> Dispatch(IDataProtectionProvider protection)
            {
                await using var db = new AlRabeeDbContext(options);
                return await new IdentityMailDispatcher(db, protection, tokens, sender, sender, clock, NullLogger<IdentityMailDispatcher>.Instance).DispatchOneAsync(false);
            }
            Assert.True(await Dispatch(wrongProtection));
            Assert.Equal(0, sender.Calls);
            clock.Now = clock.Now.AddSeconds(30);
            Assert.True(await Dispatch(restoredProtection));
            Assert.Equal(1, sender.Calls);
            Assert.Equal(pending.Digest, sender.Digest);
            await using (var db = new AlRabeeDbContext(options))
            {
                Assert.True(await new ConfirmEmailService(new EfRegistrationStore(db, restoredProtection, clock), tokens, passwords, clock).ConfirmAsync(pending.Secret, credential));
                Assert.True(await db.Users.AnyAsync(x => x.NormalizedEmail == publicEmail.ToUpperInvariant() && x.EmailConfirmed));
            }
            CryptographicOperations.ZeroMemory(seed);
            output.WriteLine("QA04_PROTECTED_KEY_RESTORE passed: encrypted XML keys, data key rotation, old/new payload restore, wrong certificate denial, actual staff MFA and pending identity mail recovery. Synthetic certificate retained; certificate rollover and external backup custody not tested.");
        }
        finally { root.Delete(true); }
    }

    private static ServiceProvider Provider(DirectoryInfo directory, X509Certificate2 certificate)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection().PersistKeysToFileSystem(directory).SetApplicationName(ApplicationName).ProtectKeysWithCertificate(certificate);
        return services.BuildServiceProvider();
    }
    private static X509Certificate2 Certificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Synthetic QA04", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(2));
    }
    private static void AssertEncrypted(FileInfo file)
    {
        var xml = XDocument.Load(file.FullName);
        Assert.Contains(xml.Descendants(), x => x.Name.LocalName == "encryptedSecret");
        Assert.DoesNotContain(xml.Descendants(), x => x.Name.LocalName == "masterKey");
    }
    private sealed class SyntheticClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class SyntheticSender : IVerificationEmailSender, AlRabee.Application.Identity.Recovery.IPasswordRecoverySender
    {
        public int Calls { get; private set; }
        public string? Digest { get; private set; }
        public Task<bool> TrySendAsync(string email, IssuedVerificationToken token, CancellationToken ct = default)
        {
            Calls++;
            Digest = token.Digest;
            return Task.FromResult(true);
        }
        public Task<bool> TrySendRecoveryAsync(string email, IssuedVerificationToken token, CancellationToken ct = default) => throw new InvalidOperationException("Unexpected recovery delivery in verification fixture.");
    }
}
