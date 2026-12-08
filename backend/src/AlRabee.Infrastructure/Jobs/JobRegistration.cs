using AlRabee.Application.Jobs;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.Infrastructure.Jobs;

public static class JobRegistration
{
    public static IServiceCollection AddStaffJobs(this IServiceCollection services)
    {
        services.AddScoped<IStaffJobs, EfStaffJobs>();
        services.AddScoped<IPublicJobSearch, EfPublicJobSearch>();
        services.AddScoped<IPublicJobDetail, EfPublicJobDetail>();
        services.AddScoped<ISavedJobs, EfSavedJobs>();
        services.AddScoped<AlRabee.Application.Applications.ICandidateApplications, AlRabee.Infrastructure.Applications.EfCandidateApplications>();
        services.AddScoped<AlRabee.Application.Applications.IApplicationLifecycle, AlRabee.Infrastructure.Applications.EfApplicationLifecycle>();
        services.AddScoped<AlRabee.Application.Applications.IStaffCandidates, AlRabee.Infrastructure.Applications.EfStaffCandidates>();
        return services;
    }
}
