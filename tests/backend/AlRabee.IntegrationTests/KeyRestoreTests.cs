using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AlRabee.IntegrationTests;

public sealed class KeyRestoreTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void Restored_encrypted_key_ring_and_certificate_recover_protected_data()
    {
        var root = Directory.CreateTempSubdirectory("alrabee-key-restore-").FullName;
        try
        {
            var original = Directory.CreateDirectory(Path.Combine(root, "original")).FullName;
            var restored = Directory.CreateDirectory(Path.Combine(root, "restored")).FullName;
            var empty = Directory.CreateDirectory(Path.Combine(root, "empty")).FullName;
            var wrong = Directory.CreateDirectory(Path.Combine(root, "wrong")).FullName;
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            var certificate = Path.Combine(original, "synthetic.pfx");
            var wrongCertificate = Path.Combine(wrong, "synthetic.pfx");
            CreateCertificate(certificate, password);
            CreateCertificate(wrongCertificate, password);
            WebApplicationFactory<Program> Host(string keys, string cert) =>
                factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["WebSessions:KeyRingDirectory"] = keys,
                    ["WebSessions:KeyEncryptionCertificatePath"] = cert,
                    ["WebSessions:KeyEncryptionCertificatePassword"] = password
                })));
            const string purpose = "AlRabee.Privacy.CvTicket.v1";
            const string payload = "synthetic protected ticket";
            string protectedData;
            using (var source = Host(original, certificate))
            {
                var provider = source.Services.GetRequiredService<IDataProtectionProvider>();
                protectedData = provider.CreateProtector(purpose).Protect(payload);
            }
            var key = Assert.Single(Directory.GetFiles(original, "key-*.xml"));
            Assert.Contains("encryptedSecret", File.ReadAllText(key));
            foreach (var path in new[] { restored, wrong }) File.Copy(key, Path.Combine(path, Path.GetFileName(key)));
            File.Copy(certificate, Path.Combine(restored, "synthetic.pfx"));
            Directory.Delete(original, true);
            using (var recovery = Host(restored, Path.Combine(restored, "synthetic.pfx")))
            {
                var provider = recovery.Services.GetRequiredService<IDataProtectionProvider>();
                Assert.Equal(payload, provider.CreateProtector(purpose).Unprotect(protectedData));
                Assert.Throws<CryptographicException>(() => provider.CreateProtector("wrong-purpose").Unprotect(protectedData));
            }
            using (var missing = Host(empty, Path.Combine(restored, "synthetic.pfx")))
                Assert.Throws<CryptographicException>(() => missing.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(purpose).Unprotect(protectedData));
            using (var invalid = Host(wrong, wrongCertificate))
                Assert.Throws<CryptographicException>(() => invalid.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(purpose).Unprotect(protectedData));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Two_certificate_transition_preserves_old_and_new_payloads_across_hosts()
    {
        var root = Directory.CreateTempSubdirectory("alrabee-cert-transition-");
        try
        {
            var keys = root.CreateSubdirectory("keys");
            var oldPath = Path.Combine(root.FullName, "old.pfx");
            var newPath = Path.Combine(root.FullName, "new.pfx");
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            CreateCertificate(oldPath, password);
            CreateCertificate(newPath, password);
            using var oldCert = X509CertificateLoader.LoadPkcs12FromFile(oldPath, password);
            using var newCert = X509CertificateLoader.LoadPkcs12FromFile(newPath, password);
            var now = DateTimeOffset.UtcNow;
            void Rotate(X509Certificate2 active, X509Certificate2 other, DateTimeOffset activation)
            {
                var services = new ServiceCollection();
                services.AddLogging();
                services.AddDataProtection().PersistKeysToFileSystem(keys).SetApplicationName("AlRabee.WebSessions.v1")
                    .ProtectKeysWithCertificate(active).UnprotectKeysWithAnyCertificate(active, other);
                using var sp = services.BuildServiceProvider();
                sp.GetRequiredService<IKeyManager>().CreateNewKey(activation, now.AddDays(90));
            }
            WebApplicationFactory<Program> Host(string active, string additional) =>
                factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["WebSessions:KeyRingDirectory"] = keys.FullName,
                    ["WebSessions:KeyEncryptionCertificatePath"] = active,
                    ["WebSessions:KeyEncryptionCertificatePassword"] = password,
                    ["WebSessions:KeyDecryptionCertificatePath"] = additional,
                    ["WebSessions:KeyDecryptionCertificatePassword"] = additional.Length == 0 ? "" : password
                })));
            IDataProtector Probe(WebApplicationFactory<Program> host) => host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("QA04.certificate-transition");
            Rotate(oldCert, newCert, now.AddDays(-1));
            string oldPayload;
            using (var before = Host(oldPath, "")) oldPayload = Probe(before).Protect("before transition");
            using (var prepared = Host(oldPath, newPath)) Assert.Equal("before transition", Probe(prepared).Unprotect(oldPayload));
            Rotate(newCert, oldCert, now.AddMinutes(-1));
            string newPayload;
            using (var switched = Host(newPath, oldPath))
            {
                Assert.Equal("before transition", Probe(switched).Unprotect(oldPayload));
                newPayload = Probe(switched).Protect("after transition");
            }
            using (var prepared = Host(oldPath, newPath)) Assert.Equal("after transition", Probe(prepared).Unprotect(newPayload));
            using (var restarted = Host(newPath, oldPath))
            {
                Assert.Equal("before transition", Probe(restarted).Unprotect(oldPayload));
                Assert.Equal("after transition", Probe(restarted).Unprotect(newPayload));
            }
            using (var newOnly = Host(newPath, ""))
            {
                Assert.Equal("after transition", Probe(newOnly).Unprotect(newPayload));
                Assert.Throws<CryptographicException>(() => Probe(newOnly).Unprotect(oldPayload));
            }
            using (var oldOnly = Host(oldPath, "")) Assert.Throws<CryptographicException>(() => Probe(oldOnly).Unprotect(newPayload));
            using (var duplicate = Host(newPath, newPath)) Assert.ThrowsAny<Exception>(() => _ = duplicate.Services);
            using (var missing = Host(newPath, Path.Combine(root.FullName, "missing.pfx"))) Assert.ThrowsAny<Exception>(() => _ = missing.Services);
        }
        finally { root.Delete(true); }
    }

    private static void CreateCertificate(string path, string password)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Synthetic QA Restore", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));
        File.WriteAllBytes(path, cert.Export(X509ContentType.Pfx, password));
    }
}
