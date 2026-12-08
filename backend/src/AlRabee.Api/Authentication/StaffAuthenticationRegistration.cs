using AlRabee.Api.Configuration;
using AlRabee.Domain.Authorization;
using Microsoft.AspNetCore.Authentication;

namespace AlRabee.Api.Authentication;

internal static class StaffAuthenticationRegistration
{
    public static IServiceCollection AddStaffAuthentication(this IServiceCollection services)
    {
        services.AddOptions<StaffAuthenticationOptions>().BindConfiguration(StaffAuthenticationOptions.SectionName)
            .Validate(x => x.IsValid(), "Staff web authentication requires an exact HTTPS origin and enabled staff auth.").ValidateOnStart();
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, StaffAuthenticationHandler>(StaffAuthenticationHandler.SchemeName, _ => { })
            .AddScheme<AuthenticationSchemeOptions, StaffAuthenticationHandler>(StaffAuthenticationHandler.WebScheme, _ => { });
        var authorization = services.AddAuthorizationBuilder();
        foreach (var web in new[] { false, true })
        {
            var scheme = web ? StaffAuthenticationHandler.WebScheme : StaffAuthenticationHandler.SchemeName;
            authorization.AddPolicy(web ? StaffAuthenticationHandler.WebPolicy : StaffAuthenticationHandler.Policy, policy =>
                policy.AddAuthenticationSchemes(scheme).RequireAuthenticatedUser()
                    .RequireClaim("identity_scope", "staff").RequireClaim("staff_mfa", "verified"));
            foreach (var permission in Enum.GetValues<StaffPermission>())
                authorization.AddPolicy(StaffAuthenticationHandler.PermissionPolicy(permission, web), policy =>
                    policy.AddAuthenticationSchemes(scheme).RequireAuthenticatedUser()
                        .RequireClaim("identity_scope", "staff").RequireClaim("staff_mfa", "verified")
                        .RequireClaim("staff_permission", permission.ToString()));
        }
        return services;
    }
}
