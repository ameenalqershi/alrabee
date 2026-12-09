using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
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

    private static void CreateCertificate(string path, string password)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Synthetic QA Restore", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));
        File.WriteAllBytes(path, cert.Export(X509ContentType.Pfx, password));
    }
}
