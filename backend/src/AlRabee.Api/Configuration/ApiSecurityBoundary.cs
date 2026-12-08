namespace AlRabee.Api.Configuration;

/// <summary>Transport boundary before auth, throttling or body parsing. Development hosts may use HTTP for tests.</summary>
internal sealed class ApiSecurityBoundary(RequestDelegate next, IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        if (!environment.IsDevelopment())
        {
            if (!context.Request.IsHttps)
            {
                await Results.Problem(statusCode: 403, title: "HTTPS required.").ExecuteAsync(context);
                return;
            }
            context.Response.Headers.StrictTransportSecurity = "max-age=31536000";
        }
        await next(context);
    }
}
