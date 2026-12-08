using AlRabee.Application.SystemInfo;
using AlRabee.Application.Authorization;
using AlRabee.Infrastructure.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlRabee.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAlRabeeInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ISystemInfoQuery, SystemInfoQuery>();
        services.TryAddScoped<IResourceAccessReader, EfResourceAccessReader>();
        services.TryAddScoped<RecruitmentAuthorizer>();
        return services;
    }
}
