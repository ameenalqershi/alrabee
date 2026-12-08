using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace AlRabee.Api.Configuration;

internal static class RegistrationRateLimits
{
    public const string Policy = "public-registration";

    public static IServiceCollection AddRegistrationRateLimits(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                context.Request.Path.StartsWithSegments("/api/v1/accounts")
                    ? RateLimitPartition.GetFixedWindowLimiter("registration-global", _ => Window(120))
                    : RateLimitPartition.GetNoLimiter("other"));
            options.AddPolicy(Policy, context =>
                RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => Window(20)));
        });
        return services;
    }

    private static FixedWindowRateLimiterOptions Window(int count) => new()
    {
        PermitLimit = count, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
    };
}
