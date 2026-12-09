using AlRabee.Api.Configuration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using System.Security.Cryptography.X509Certificates;

namespace AlRabee.Api.Authentication;

/// <summary>Reads final bound options from the built host, not early bootstrap configuration.</summary>
internal sealed class ConfiguredDataProtectionProvider : IDataProtectionProvider, IDisposable
{
    private readonly IDataProtectionProvider _provider;
    private readonly X509Certificate2? _certificate;
    private readonly X509Certificate2? _decryptionCertificate;

    public ConfiguredDataProtectionProvider(IOptions<WebSessionOptions> options, IOptions<StaffAuthenticationOptions> staffOptions, IOptions<AlRabee.Infrastructure.Identity.VerificationEmailOptions> mailOptions, IHostEnvironment environment)
    {
        var web = options.Value;
        if (!web.HasValidDecryptionCertificateConfiguration())
            throw new InvalidOperationException("Additional Data Protection decryption certificate requires a complete shared key configuration and an absolute path and password.");
        if ((web.Enabled || staffOptions.Value.Enabled || mailOptions.Value.Enabled) && !environment.IsDevelopment() && !web.HasSharedKeyConfiguration())
            throw new InvalidOperationException("Production web sessions, staff identities and identity mail require an encrypted shared Data Protection key ring.");

        if (!web.HasSharedKeyConfiguration())
        {
            // Browser sessions are disabled or explicitly in development. No persistent unencrypted keys.
            _provider = new EphemeralDataProtectionProvider();
            return;
        }

        if (!Directory.Exists(web.KeyRingDirectory) || !File.Exists(web.KeyEncryptionCertificatePath))
            throw new InvalidOperationException("Provision the shared key directory and certificate before startup.");

        var certificate = X509CertificateLoader.LoadPkcs12FromFile(web.KeyEncryptionCertificatePath,
            web.KeyEncryptionCertificatePassword);
        X509Certificate2? decryptionCertificate = null;
        try
        {
            if (!certificate.HasPrivateKey)
                throw new InvalidOperationException("Data Protection certificate must contain a private key.");
            if (web.HasAdditionalDecryptionCertificate())
            {
                if (!File.Exists(web.KeyDecryptionCertificatePath))
                    throw new InvalidOperationException("Provision the additional Data Protection decryption certificate before startup.");
                decryptionCertificate = X509CertificateLoader.LoadPkcs12FromFile(web.KeyDecryptionCertificatePath,
                    web.KeyDecryptionCertificatePassword);
                if (!decryptionCertificate.HasPrivateKey || decryptionCertificate.Thumbprint == certificate.Thumbprint)
                    throw new InvalidOperationException("Additional decryption certificate must contain a private key and differ from the active certificate.");
            }
            _provider = DataProtectionProvider.Create(new DirectoryInfo(web.KeyRingDirectory), builder =>
            {
                builder.SetApplicationName("AlRabee.WebSessions.v1").ProtectKeysWithCertificate(certificate);
                if (decryptionCertificate is not null)
                    builder.UnprotectKeysWithAnyCertificate(certificate, decryptionCertificate);
            });
            _certificate = certificate;
            _decryptionCertificate = decryptionCertificate;
        }
        catch
        {
            decryptionCertificate?.Dispose();
            certificate.Dispose();
            throw;
        }
    }

    public IDataProtector CreateProtector(string purpose) => _provider.CreateProtector(purpose);
    public void Dispose()
    {
        if (_provider is IDisposable disposable) disposable.Dispose();
        _decryptionCertificate?.Dispose();
        _certificate?.Dispose();
    }
}
