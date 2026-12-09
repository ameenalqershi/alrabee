using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace AlRabee.Api.Configuration;

internal static class RegistrationRateLimits
{
    public const string Policy = "public-registration";
    public const string SessionPolicy = "public-session-credentials";

    public static IServiceCollection AddRegistrationRateLimits(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                context.Request.Path.StartsWithSegments("/api/v1/accounts")
                    ? RateLimitPartition.GetFixedWindowLimiter("registration-global", _ => Window(120))
                    : (context.Request.Path.StartsWithSegments("/api/v1/staff/sessions/login") || context.Request.Path.StartsWithSegments("/api/v1/staff/web/sessions/login") || context.Request.Path.StartsWithSegments("/api/v1/sessions") || context.Request.Path.StartsWithSegments("/api/v1/web/sessions")) &&
                      (context.Request.Path.Value?.TrimEnd('/').EndsWith("/login", StringComparison.OrdinalIgnoreCase) == true ||
                       context.Request.Path.Value?.TrimEnd('/').EndsWith("/refresh", StringComparison.OrdinalIgnoreCase) == true ||
                       context.Request.Path.StartsWithSegments("/api/v1/sessions/recovery"))
                        ? RateLimitPartition.GetFixedWindowLimiter("sessions-global", _ => Window(120))
                        : RateLimitPartition.GetNoLimiter("other"));
            options.AddConcurrencyLimiter("cv-upload", limits => { limits.PermitLimit = 8; limits.QueueLimit = 0; });
            options.AddPolicy(Policy, context =>
                RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => Window(20)));
            options.AddPolicy(SessionPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => Window(20)));
        });
        return services;
    }

    private static FixedWindowRateLimiterOptions Window(int count) => new()
    {
        PermitLimit = count,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
        AutoReplenishment = true
    };
}
