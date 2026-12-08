using AlRabee.Api.Configuration;
using Microsoft.AspNetCore.Authentication;

namespace AlRabee.Api.Authentication;

internal static class PublicSessionAuthenticationRegistration
{
    public static IServiceCollection AddPublicSessionAuthentication(this IServiceCollection services)
    {
        services.AddOptions<PublicSessionOptions>().BindConfiguration(PublicSessionOptions.SectionName);
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, PublicSessionAuthentication>(PublicSessionAuthentication.SchemeName, _ => { });
        services.AddAuthorizationBuilder()
            .AddPolicy(PublicSessionAuthentication.Policy, policy => policy
                .AddAuthenticationSchemes(PublicSessionAuthentication.SchemeName)
                .RequireAuthenticatedUser()
                .RequireClaim("identity_scope", "public")
                .RequireRole("Candidate", "Employer"));
        return services;
    }
}
