using AlRabee.Application.Organizations;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.Infrastructure.Organizations;

public static class OrganizationRegistration
{
    public static IServiceCollection AddOrganizations(this IServiceCollection services)
    {
        services.AddScoped<IOrganizations, EfOrganizations>();
        return services;
    }
}
