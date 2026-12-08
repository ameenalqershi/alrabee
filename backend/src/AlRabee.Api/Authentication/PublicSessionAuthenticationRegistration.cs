using AlRabee.Api.Configuration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography.X509Certificates;

namespace AlRabee.Api.Authentication;

internal static class PublicSessionAuthenticationRegistration
{
    public static IServiceCollection AddPublicSessionAuthentication(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<PublicSessionOptions>().BindConfiguration(PublicSessionOptions.SectionName);
        services.AddOptions<WebSessionOptions>().BindConfiguration(WebSessionOptions.SectionName)
            .Validate(x => x.IsValid(), "Enabled web sessions require an exact HTTPS origin.").ValidateOnStart();
        var web = configuration.GetSection(WebSessionOptions.SectionName).Get<WebSessionOptions>() ?? new WebSessionOptions();
        if (web.Enabled && !environment.IsDevelopment() && !web.HasSharedKeyConfiguration())
            throw new InvalidOperationException("Production web sessions require an encrypted shared Data Protection key ring.");
        if (web.Enabled && web.HasSharedKeyConfiguration())
        {
            if (!Directory.Exists(web.KeyRingDirectory) || !File.Exists(web.KeyEncryptionCertificatePath))
                throw new InvalidOperationException("Provision the shared key directory and certificate before startup.");
            var certificate = X509CertificateLoader.LoadPkcs12FromFile(web.KeyEncryptionCertificatePath, web.KeyEncryptionCertificatePassword);
            if (!certificate.HasPrivateKey)
            {
                certificate.Dispose();
                throw new InvalidOperationException("Data Protection certificate must contain a private key.");
            }
            // Container owns this certificate for the lifetime of the key services.
            services.AddSingleton<KeyRingCertificateLifetime>(_ => new KeyRingCertificateLifetime(certificate));
            services.AddDataProtection().SetApplicationName("AlRabee.WebSessions.v1")
                .PersistKeysToFileSystem(new DirectoryInfo(web.KeyRingDirectory)).ProtectKeysWithCertificate(certificate);
        }
        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "__Host-AlRabeeCsrf";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, PublicSessionAuthentication>(PublicSessionAuthentication.SchemeName, _ => { })
            .AddScheme<AuthenticationSchemeOptions, PublicSessionAuthentication>(PublicSessionAuthentication.WebScheme, _ => { });
        services.AddAuthorizationBuilder()
            .AddPolicy(PublicSessionAuthentication.Policy, policy => policy
                .AddAuthenticationSchemes(PublicSessionAuthentication.SchemeName)
                .RequireAuthenticatedUser()
                .RequireClaim("identity_scope", "public")
                .RequireRole("Candidate", "Employer"))
            .AddPolicy(PublicSessionAuthentication.WebPolicy, policy => policy
                .AddAuthenticationSchemes(PublicSessionAuthentication.WebScheme)
                .RequireAuthenticatedUser().RequireClaim("identity_scope", "public").RequireRole("Candidate", "Employer"));
        return services;
    }

    internal sealed class KeyRingCertificateLifetime(X509Certificate2 certificate) : IDisposable
    {
        public void Dispose() => certificate.Dispose();
    }
}
