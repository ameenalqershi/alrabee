using AlRabee.Api.Configuration;
using AlRabee.Application.Identity.Security;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AlRabee.Api.Authentication;

internal sealed class DistributedCredentialLimitMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IOptions<DistributedCredentialLimitOptions> options)
    {
        var scope = Scope(context.Request);
        if (!options.Value.Enabled || scope is null)
        {
            await next(context);
            return;
        }
        bool allowed;
        try
        {
            allowed = await context.RequestServices.GetRequiredService<ICredentialThrottle>()
                .TryAcquireAsync(scope, context.Connection.RemoteIpAddress?.ToString() ?? "unknown", context.RequestAborted);
        }
        catch (Exception error) when (error is NpgsqlException or TimeoutException or InvalidOperationException)
        {
            // A missing or unavailable shared limiter must not fall back to accepting credential attempts.
            await Results.Problem(statusCode: 503, title: "Credential protection is unavailable.").ExecuteAsync(context);
            return;
        }
        if (!allowed)
        {
            context.Response.Headers.RetryAfter = "60";
            await Results.Problem(statusCode: 429, title: "Too many credential requests.").ExecuteAsync(context);
            return;
        }
        await next(context);
    }

    private static string? Scope(HttpRequest request)
    {
        if (!HttpMethods.IsPost(request.Method)) return null;
        if (request.Path.StartsWithSegments("/api/v1/accounts")) return "registration";
        if (request.Path.StartsWithSegments("/api/v1/staff/sessions/login") || request.Path.StartsWithSegments("/api/v1/staff/web/sessions/login")) return "sessions";
        if (request.Path.StartsWithSegments("/api/v1/sessions/recovery")) return "sessions";
        if (!request.Path.StartsWithSegments("/api/v1/sessions") && !request.Path.StartsWithSegments("/api/v1/web/sessions")) return null;
        var path = request.Path.Value?.TrimEnd('/');
        return path?.EndsWith("/login", StringComparison.OrdinalIgnoreCase) == true ||
            path?.EndsWith("/refresh", StringComparison.OrdinalIgnoreCase) == true ? "sessions" : null;
    }
}
