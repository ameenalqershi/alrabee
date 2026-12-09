using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Api.Contracts.V1;
using AlRabee.Application.Identity.Sessions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Endpoints;

/// <summary>Same-origin browser session boundary. No bearer secrets appear in response JSON.</summary>
internal static class WebSessionEndpoints
{
    public static IEndpointRouteBuilder MapWebSessionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/web/sessions").WithTags("WebSessions");
        group.MapGet("/csrf", CsrfAsync).AllowAnonymous().WithName("GetWebSessionCsrf").Produces<CsrfResponse>().ProducesProblem(503);
        group.MapPost("/login", LoginAsync).AllowAnonymous().WithName("LoginWebSession")
            .RequireRateLimiting(RegistrationRateLimits.SessionPolicy).Produces<SessionResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(429).ProducesProblem(503);
        group.MapPost("/refresh", RefreshAsync).AllowAnonymous().WithName("RefreshWebSession")
            .RequireRateLimiting(RegistrationRateLimits.SessionPolicy).Produces<SessionResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(429).ProducesProblem(503);
        group.MapGet("/current", CurrentAsync).RequireAuthorization(PublicSessionAuthentication.WebPolicy).WithName("GetCurrentWebSession")
            .Produces<SessionResponse>().ProducesProblem(401).ProducesProblem(503);
        group.MapPost("/logout", LogoutAsync).AllowAnonymous().WithName("LogoutWebSession")
            .Produces(204).ProducesProblem(400).ProducesProblem(503);
        group.MapGet("/", ListAsync).RequireAuthorization(PublicSessionAuthentication.WebPolicy).WithName("ListWebSessions")
            .Produces<SessionResponse[]>().ProducesProblem(401).ProducesProblem(503);
        group.MapDelete("/{sessionId:guid}", RevokeAsync).RequireAuthorization(PublicSessionAuthentication.WebPolicy).WithName("RevokeWebSession")
            .Produces(204).ProducesProblem(400).ProducesProblem(401).ProducesProblem(404).ProducesProblem(503);
        group.MapPost("/logout-all", LogoutAllAsync).RequireAuthorization(PublicSessionAuthentication.WebPolicy).WithName("LogoutAllWebSessions")
            .Produces(204).ProducesProblem(400).ProducesProblem(401).ProducesProblem(503);
        return endpoints;
    }

    private static bool Available(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return context.Request.IsHttps && context.RequestServices.GetRequiredService<IOptions<WebSessionOptions>>().Value.Enabled
            && context.RequestServices.GetRequiredService<IOptions<PublicSessionOptions>>().Value.Enabled;
    }

    private static async Task LoadIdentity(HttpContext context)
    {
        var result = await context.AuthenticateAsync(PublicSessionAuthentication.WebScheme);
        context.User = result.Principal ?? new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
    }

    private static async Task<bool> ValidMutation(HttpContext context, IAntiforgery antiforgery)
    {
        var origin = context.RequestServices.GetRequiredService<IOptions<WebSessionOptions>>().Value.Origin;
        if (context.Request.Headers.Origin.Count != 1 || !string.Equals(context.Request.Headers.Origin.ToString(), origin, StringComparison.Ordinal)
            || context.Request.Headers["X-CSRF-TOKEN"].Count != 1)
            return false;
        await LoadIdentity(context);
        try { await antiforgery.ValidateRequestAsync(context); return true; }
        catch (AntiforgeryValidationException) { return false; }
    }

    private static async Task<IResult> CsrfAsync(HttpContext context, IAntiforgery antiforgery)
    {
        if (!Available(context)) return Unavailable();
        await LoadIdentity(context);
        var tokens = antiforgery.GetAndStoreTokens(context);
        return Results.Ok(new CsrfResponse(tokens.RequestToken!));
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, HttpContext context, IAntiforgery antiforgery, CancellationToken ct)
    {
        if (!Available(context)) return Unavailable();
        if (!await ValidMutation(context, antiforgery)) return InvalidCsrf();
        if (await AccountCredentialLimit.CheckAsync(context, "public-login", request.Email, ct) is { } limited) return limited;
        var service = context.RequestServices.GetRequiredService<PublicSessionService>();
        var grant = await service.LoginAsync(request.Email, request.Password, ct);
        if (grant is null) return Results.Problem(statusCode: 401, title: "Invalid credentials or session.");
        // Revoke the previous browser session when switching accounts, if still active.
        await service.LogoutAsync(context.Request.Cookies[WebSessionOptions.AccessCookie], ct);
        WriteCookies(context, grant);
        return Results.Ok(SessionResponse.From(grant.Identity));
    }

    private static async Task<IResult> RefreshAsync(HttpContext context, IAntiforgery antiforgery, CancellationToken ct)
    {
        if (!Available(context)) return Unavailable();
        if (!await ValidMutation(context, antiforgery)) return InvalidCsrf();
        var grant = await context.RequestServices.GetRequiredService<PublicSessionService>()
            .RefreshAsync(context.Request.Cookies[WebSessionOptions.RefreshCookie], ct);
        if (grant is null)
        {
            ClearCookies(context);
            return Results.Problem(statusCode: 401, title: "Invalid credentials or session.");
        }
        WriteCookies(context, grant);
        return Results.Ok(SessionResponse.From(grant.Identity));
    }

    private static async Task<IResult> CurrentAsync(HttpContext context, CancellationToken ct)
    {
        if (!Available(context)) return Unavailable();
        var session = await context.RequestServices.GetRequiredService<PublicSessionService>()
            .AuthenticateAsync(context.Request.Cookies[WebSessionOptions.AccessCookie], ct);
        return session is null ? Results.Problem(statusCode: 401) : Results.Ok(SessionResponse.From(session));
    }

    private static async Task<IResult> LogoutAsync(HttpContext context, IAntiforgery antiforgery, CancellationToken ct)
    {
        if (!Available(context)) return Unavailable();
        if (!await ValidMutation(context, antiforgery)) return InvalidCsrf();
        var service = context.RequestServices.GetRequiredService<PublicSessionService>();
        // A valid refresh can recover an expired access token solely to revoke its family.
        if (!await service.LogoutAsync(context.Request.Cookies[WebSessionOptions.AccessCookie], ct))
        {
            var grant = await service.RefreshAsync(context.Request.Cookies[WebSessionOptions.RefreshCookie], ct);
            if (grant is not null) await service.LogoutAsync(grant.Secrets.AccessToken, ct);
        }
        ClearCookies(context);
        return Results.NoContent();
    }

    private static Guid Owner(HttpContext context) => Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static async Task<IResult> ListAsync(HttpContext context, ISessionManagement management, TimeProvider clock, CancellationToken ct)
    {
        if (!Available(context)) return Unavailable();
        return Results.Ok((await management.ListAsync(Owner(context), clock.GetUtcNow(), ct)).Select(SessionResponse.From).ToArray());
    }

    private static async Task<IResult> RevokeAsync(Guid sessionId, HttpContext context, IAntiforgery antiforgery,
        ISessionManagement management, TimeProvider clock, CancellationToken ct)
    {
        if (!Available(context)) return Unavailable();
        if (!await ValidMutation(context, antiforgery)) return InvalidCsrf();
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        if (!await management.RevokeAsync(Owner(context), sessionId, clock.GetUtcNow(), ct)) return Results.Problem(statusCode: 404);
        if (context.User.FindFirstValue("session_id") == sessionId.ToString("D")) ClearCookies(context);
        return Results.NoContent();
    }

    private static async Task<IResult> LogoutAllAsync(HttpContext context, IAntiforgery antiforgery,
        ISessionManagement management, TimeProvider clock, CancellationToken ct)
    {
        if (!Available(context)) return Unavailable();
        if (!await ValidMutation(context, antiforgery)) return InvalidCsrf();
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        await management.RevokeAllAsync(Owner(context), clock.GetUtcNow(), ct);
        ClearCookies(context);
        return Results.NoContent();
    }

    private static CookieOptions Cookie(DateTimeOffset? expiry = null) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        Expires = expiry,
        IsEssential = true
    };

    private static void WriteCookies(HttpContext context, SessionGrant grant)
    {
        context.Response.Cookies.Append(WebSessionOptions.AccessCookie, grant.Secrets.AccessToken, Cookie(grant.Identity.AccessExpiresAt));
        context.Response.Cookies.Append(WebSessionOptions.RefreshCookie, grant.Secrets.RefreshToken, Cookie(grant.Identity.ExpiresAt));
    }

    private static void ClearCookies(HttpContext context)
    {
        context.Response.Cookies.Delete(WebSessionOptions.AccessCookie, Cookie());
        context.Response.Cookies.Delete(WebSessionOptions.RefreshCookie, Cookie());
    }

    private static IResult InvalidCsrf() => Results.Problem(statusCode: 400, title: "Invalid browser request.");
    private static IResult Unavailable() => Results.Problem(statusCode: 503, title: "Web sessions unavailable.");
}
