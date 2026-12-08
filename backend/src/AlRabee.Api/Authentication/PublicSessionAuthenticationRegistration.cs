using AlRabee.Api.Configuration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlRabee.Api.Authentication;

internal static class PublicSessionAuthenticationRegistration
{
    public static IServiceCollection AddPublicSessionAuthentication(this IServiceCollection services)
    {
        services.AddOptions<PublicSessionOptions>().BindConfiguration(PublicSessionOptions.SectionName);
        services.AddOptions<WebSessionOptions>().BindConfiguration(WebSessionOptions.SectionName)
            .Validate(x => x.IsValid(), "Enabled web sessions require an exact HTTPS origin.").ValidateOnStart();
        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "__Host-AlRabeeCsrf";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        services.Replace(ServiceDescriptor.Singleton<IDataProtectionProvider, ConfiguredDataProtectionProvider>());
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
        services.AddAuthorizationBuilder()
            .AddPolicy("CandidateBearer", policy => policy.AddAuthenticationSchemes(PublicSessionAuthentication.SchemeName)
                .RequireAuthenticatedUser().RequireClaim("identity_scope", "public").RequireRole("Candidate"))
            .AddPolicy("CandidateWeb", policy => policy.AddAuthenticationSchemes(PublicSessionAuthentication.WebScheme)
                .RequireAuthenticatedUser().RequireClaim("identity_scope", "public").RequireRole("Candidate"));
        services.AddAuthorizationBuilder()
            .AddPolicy("EmployerBearer", policy => policy.AddAuthenticationSchemes(PublicSessionAuthentication.SchemeName)
                .RequireAuthenticatedUser().RequireClaim("identity_scope", "public").RequireRole("Employer"))
            .AddPolicy("EmployerWeb", policy => policy.AddAuthenticationSchemes(PublicSessionAuthentication.WebScheme)
                .RequireAuthenticatedUser().RequireClaim("identity_scope", "public").RequireRole("Employer"));
        return services;
    }

}
