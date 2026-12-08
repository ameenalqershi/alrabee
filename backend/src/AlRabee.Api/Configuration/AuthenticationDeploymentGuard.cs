using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Readiness;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Configuration;

/// <summary>Production must never silently fall back to process-local credential protection.</summary>
internal static class AuthenticationDeploymentGuard
{
    public static void Validate(IServiceProvider services, IHostEnvironment environment)
    {
        var sessions = services.GetRequiredService<IOptions<PublicSessionOptions>>().Value.Enabled;
        var web = services.GetRequiredService<IOptions<WebSessionOptions>>().Value.Enabled;
        var registration = services.GetRequiredService<IOptions<VerificationEmailOptions>>().Value.Enabled;
        var staff = services.GetRequiredService<IOptions<StaffAuthenticationOptions>>().Value.Enabled;
        if (staff && !services.GetRequiredService<IOptions<WebSessionOptions>>().Value.HasSharedKeyConfiguration())
            throw new InvalidOperationException("Staff authentication requires encrypted persistent Data Protection keys.");
        if (web && !sessions)
            throw new InvalidOperationException("Web sessions require public session services.");
        if (environment.IsDevelopment()) return;
        if ((sessions || registration || staff) &&
            (!services.GetRequiredService<IOptions<DistributedCredentialLimitOptions>>().Value.Enabled ||
             !services.GetRequiredService<IOptions<RuntimeDependencyOptions>>().Value.Enabled ||
             !services.GetRequiredService<IOptions<SessionMaintenanceOptions>>().Value.Enabled))
            throw new InvalidOperationException("Production authentication requires configured runtime dependencies, shared limits and retention.");
        var runtime = services.GetRequiredService<IOptions<RuntimeDependencyOptions>>().Value;
        if (runtime.Enabled && (!runtime.VerifyPostgresTls || !runtime.RequireCurrentSchema))
            throw new InvalidOperationException("Production database requires verified TLS and current-schema readiness.");
        if (sessions && !services.GetRequiredService<IOptions<WebSessionOptions>>().Value.HasSharedKeyConfiguration())
            throw new InvalidOperationException("Production public sessions require encrypted persistent Data Protection keys for download tickets.");
        if (!runtime.Enabled && (services.GetRequiredService<IOptions<AlRabee.Infrastructure.Operations.ExpirationOptions>>().Value.Enabled ||
            services.GetRequiredService<IOptions<AlRabee.Infrastructure.Notifications.NotificationWorkerOptions>>().Value.Enabled ||
            services.GetRequiredService<IOptions<AlRabee.Infrastructure.Privacy.PrivacyRetentionOptions>>().Value.Enabled))
            throw new InvalidOperationException("Background workers require configured persistence.");
    }
}
