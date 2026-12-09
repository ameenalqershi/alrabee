using AlRabee.Api.Configuration;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Security;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AlRabee.Api.Authentication;

internal static class AccountCredentialLimit
{
    public static async Task<IResult?> CheckAsync(HttpContext context, string purpose, string? email, CancellationToken ct)
    {
        if (!context.RequestServices.GetRequiredService<IOptions<DistributedCredentialLimitOptions>>().Value.Enabled)
            return null;
        var address = PublicEmail.NormalizeInput(email);
        if (address is null) return null; // Malformed input is still subject to transport/global limits.
        context.Response.Headers.CacheControl = "no-store";
        try
        {
            if (await context.RequestServices.GetRequiredService<ICredentialThrottle>()
                .TryAcquireAccountAsync(purpose, address.ToUpperInvariant(), ct)) return null;
            context.Response.Headers.RetryAfter = "60";
            return Results.Problem(statusCode: 429, title: "Too many credential requests.");
        }
        catch (Exception error) when (error is NpgsqlException or TimeoutException or InvalidOperationException)
        {
            return Results.Problem(statusCode: 503, title: "Credential protection is unavailable.");
        }
    }
}
