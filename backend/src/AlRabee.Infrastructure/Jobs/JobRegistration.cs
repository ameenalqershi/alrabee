using AlRabee.Application.Jobs;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.Infrastructure.Jobs;

public static class JobRegistration
{
    public static IServiceCollection AddStaffJobs(this IServiceCollection services)
    {
        services.AddScoped<IStaffJobs, EfStaffJobs>();
        return services;
    }
}
