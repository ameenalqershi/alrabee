using AlRabee.Api.Configuration;
using AlRabee.Domain.Authorization;
using Microsoft.AspNetCore.Authentication;

namespace AlRabee.Api.Authentication;

internal static class StaffAuthenticationRegistration
{
    public static IServiceCollection AddStaffAuthentication(this IServiceCollection services)
    {
        services.AddOptions<StaffAuthenticationOptions>().BindConfiguration(StaffAuthenticationOptions.SectionName);
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, StaffAuthenticationHandler>(StaffAuthenticationHandler.SchemeName, _ => { });
        var authorization = services.AddAuthorizationBuilder();
        authorization.AddPolicy(StaffAuthenticationHandler.Policy, policy => policy.AddAuthenticationSchemes(StaffAuthenticationHandler.SchemeName)
            .RequireAuthenticatedUser().RequireClaim("identity_scope", "staff").RequireClaim("staff_mfa", "verified"));
        foreach (var permission in Enum.GetValues<StaffPermission>())
            authorization.AddPolicy(StaffAuthenticationHandler.PermissionPolicy(permission), policy => policy
                .AddAuthenticationSchemes(StaffAuthenticationHandler.SchemeName).RequireAuthenticatedUser()
                .RequireClaim("identity_scope", "staff").RequireClaim("staff_mfa", "verified")
                .RequireClaim("staff_permission", permission.ToString()));
        return services;
    }
}
