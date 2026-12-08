using AlRabee.Application.Candidates;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.Infrastructure.Candidates;

public static class CandidateRegistration
{
    public static IServiceCollection AddCandidateProfiles(this IServiceCollection services)
    {
        services.AddScoped<ICandidateProfiles, EfCandidateProfiles>();
        return services;
    }
}
