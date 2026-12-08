using AlRabee.Application.Identity.Sessions;
using AlRabee.Application.Identity.Security;
using AlRabee.Application.Identity.Recovery;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.Infrastructure.Identity;

public static class PublicSessionDependencyInjection
{
    public static IServiceCollection AddPublicSessions(this IServiceCollection services)
    {
        services.AddSingleton<ISessionTokens, OpaqueSessionTokens>();
        services.AddSingleton<LoginTimingCredential>();
        services.AddScoped<ISessionStore, EfPublicSessionStore>();
        services.AddScoped<PublicSessionService>();
        services.AddScoped<IPasswordRecoveryStore, EfPasswordRecoveryStore>();
        services.AddScoped<IPasswordRecoverySender, SmtpVerificationEmailSender>();
        services.AddScoped<PasswordRecoveryService>();
        services.AddScoped<ISessionManagement, EfSessionManagement>();
        services.AddScoped<SessionRetentionService>();
        services.AddScoped<ICredentialThrottle, PostgresCredentialThrottle>();
        services.AddOptions<SessionMaintenanceOptions>().BindConfiguration(SessionMaintenanceOptions.SectionName)
            .Validate(x => x.IsValid(), "Invalid session maintenance interval.").ValidateOnStart();
        services.AddHostedService<SessionMaintenanceWorker>();
        return services;
    }
}
