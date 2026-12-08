using AlRabee.Application.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlRabee.Infrastructure.Authorization;

public static class CentralAuthorizationRegistration
{
    public static IServiceCollection AddCentralAuthorization(this IServiceCollection services)
    {
        services.TryAddScoped<IResourceAccessReader, EfResourceAccessReader>();
        services.TryAddScoped<RecruitmentAuthorizer>();
        services.TryAddScoped<IStaffAuthentication, EfStaffAuthentication>();
        services.TryAddScoped<IStaffPermissionManagement, EfStaffPermissionManagement>();
        services.TryAddScoped<StaffProvisioning>();
        return services;
    }
}
