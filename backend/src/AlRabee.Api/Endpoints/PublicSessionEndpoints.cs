using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Api.Contracts.V1;
using AlRabee.Application.Identity.Sessions;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Endpoints;

internal static class PublicSessionEndpoints
{
    public static IEndpointRouteBuilder MapPublicSessionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/sessions").WithTags("Sessions");
        group.MapPost("/login", LoginAsync).WithName("LoginPublicAccount")
            .AllowAnonymous().RequireRateLimiting(RegistrationRateLimits.SessionPolicy)
            .Produces<SessionTokenResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(429).ProducesProblem(503);
        group.MapPost("/refresh", RefreshAsync).WithName("RefreshPublicSession")
            .AllowAnonymous().RequireRateLimiting(RegistrationRateLimits.SessionPolicy)
            .Produces<SessionTokenResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(429).ProducesProblem(503);
        group.MapGet("/current", CurrentAsync).WithName("GetCurrentPublicSession")
            .RequireAuthorization(PublicSessionAuthentication.Policy)
            .Produces<SessionResponse>().ProducesProblem(401).ProducesProblem(403);
        group.MapPost("/logout", LogoutAsync).WithName("LogoutPublicSession")
            .RequireAuthorization(PublicSessionAuthentication.Policy)
            .Produces(204).ProducesProblem(401).ProducesProblem(403);
        return endpoints;
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, HttpContext context,
        IOptions<PublicSessionOptions> options, CancellationToken cancellationToken)
    {
        NoStore(context);
        if (!options.Value.Enabled) return Unavailable();
        if (await AccountCredentialLimit.CheckAsync(context, "public-login", request.Email, cancellationToken) is { } limited) return limited;
        var service = context.RequestServices.GetRequiredService<PublicSessionService>();
        var grant = await service.LoginAsync(request.Email, request.Password, cancellationToken);
        return grant is null ? Invalid() : Results.Ok(SessionTokenResponse.From(grant));
    }

    private static async Task<IResult> RefreshAsync(RefreshSessionRequest request, HttpContext context,
        IOptions<PublicSessionOptions> options, CancellationToken cancellationToken)
    {
        NoStore(context);
        if (!options.Value.Enabled) return Unavailable();
        var service = context.RequestServices.GetRequiredService<PublicSessionService>();
        var grant = await service.RefreshAsync(request.RefreshToken, cancellationToken);
        return grant is null ? Invalid() : Results.Ok(SessionTokenResponse.From(grant));
    }

    private static async Task<IResult> CurrentAsync(HttpContext context, CancellationToken cancellationToken)
    {
        NoStore(context);
        var service = context.RequestServices.GetRequiredService<PublicSessionService>();
        var identity = await service.AuthenticateAsync(PublicSessionAuthentication.ReadBearer(context.Request), cancellationToken);
        return identity is null ? Invalid() : Results.Ok(SessionResponse.From(identity));
    }

    private static async Task<IResult> LogoutAsync(HttpContext context, CancellationToken cancellationToken)
    {
        NoStore(context);
        var service = context.RequestServices.GetRequiredService<PublicSessionService>();
        return await service.LogoutAsync(PublicSessionAuthentication.ReadBearer(context.Request), cancellationToken)
            ? Results.NoContent() : Invalid();
    }

    private static void NoStore(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.Pragma = "no-cache";
    }

    private static IResult Invalid() => Results.Problem(statusCode: 401, title: "Invalid credentials or session.");
    private static IResult Unavailable() => Results.Problem(statusCode: 503, title: "Public sessions are unavailable.");
}
