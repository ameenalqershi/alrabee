using AlRabee.Application.Candidates;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.Infrastructure.Candidates;

public static class CandidateRegistration
{
    public static IServiceCollection AddCandidateProfiles(this IServiceCollection services)
    {
        services.AddScoped<ICandidateProfiles, EfCandidateProfiles>();
        services.AddOptions<CvScannerOptions>().BindConfiguration(CvScannerOptions.SectionName)
            .Validate(x => x.IsValid(), "Invalid CV scanner configuration.").ValidateOnStart();
        services.AddScoped<ICandidateDocuments, EfCandidateDocuments>();
        services.AddSingleton<ICvScanner, ClamAvCvScanner>();
        services.AddScoped<CvStorage>();
        return services;
    }
}
