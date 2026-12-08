using AlRabee.Application.Identity.Sessions;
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
        return services;
    }
}
