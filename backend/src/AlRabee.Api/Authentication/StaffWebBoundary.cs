using AlRabee.Api.Configuration;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Authentication;

internal static class StaffWebBoundary
{
    public static bool Available(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        var options = context.RequestServices.GetRequiredService<IOptions<StaffAuthenticationOptions>>().Value;
        return context.Request.IsHttps && options.Enabled && options.WebEnabled;
    }

    public static async Task LoadIdentity(HttpContext context)
    {
        var result = await context.AuthenticateAsync(StaffAuthenticationHandler.WebScheme);
        context.User = result.Principal ?? new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
    }

    public static async Task<bool> ValidateMutation(HttpContext context, IAntiforgery antiforgery)
    {
        var origin = context.RequestServices.GetRequiredService<IOptions<StaffAuthenticationOptions>>().Value.WebOrigin;
        if (!Available(context) || context.Request.Headers.Origin.Count != 1 ||
            !string.Equals(context.Request.Headers.Origin.ToString(), origin, StringComparison.Ordinal) ||
            context.Request.Headers["X-CSRF-TOKEN"].Count != 1) return false;
        await LoadIdentity(context);
        try { await antiforgery.ValidateRequestAsync(context); return true; }
        catch (AntiforgeryValidationException) { return false; }
    }

    public static CookieOptions Cookie(DateTimeOffset? expiry = null) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        Expires = expiry,
        IsEssential = true
    };
}
