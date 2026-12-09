using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Api.Contracts.V1;
using AlRabee.Application.Authorization;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Endpoints;

internal static class StaffSessionEndpoints
{
    public static IEndpointRouteBuilder MapStaffSessionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/staff/sessions").WithTags("StaffSessions");
        group.MapPost("/login", Login).AllowAnonymous().RequireRateLimiting(RegistrationRateLimits.SessionPolicy)
            .WithName("LoginStaff").Produces<StaffTokenResponse>().ProducesProblem(401).ProducesProblem(429).ProducesProblem(503);
        group.MapGet("/current", Current).RequireAuthorization(StaffAuthenticationHandler.Policy)
            .WithName("GetCurrentStaffSession").Produces<StaffSessionResponse>().ProducesProblem(401);
        group.MapPost("/logout", Logout).RequireAuthorization(StaffAuthenticationHandler.Policy)
            .WithName("LogoutStaff").Produces(204).ProducesProblem(401);
        return endpoints;
    }

    private static async Task<IResult> Login(StaffLoginRequest request, HttpContext context, IOptions<StaffAuthenticationOptions> options, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (!options.Value.Enabled || !context.Request.IsHttps) return Results.Problem(statusCode: 503);
        if (await AccountCredentialLimit.CheckAsync(context, "staff-login", request.Email?.Trim(), ct) is { } limited) return limited;
        var grant = await context.RequestServices.GetRequiredService<IStaffAuthentication>().LoginAsync(request.Email, request.Password, request.Code, ct);
        return grant is null ? Invalid() : Results.Ok(new StaffTokenResponse(grant.AccessToken, StaffSessionResponse.From(grant.Identity)));
    }

    private static async Task<IResult> Current(HttpContext context, IStaffAuthentication service, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        var identity = await service.AuthenticateAsync(PublicSessionAuthentication.ReadBearer(context.Request), ct);
        return identity is null ? Invalid() : Results.Ok(StaffSessionResponse.From(identity));
    }

    private static async Task<IResult> Logout(HttpContext context, IStaffAuthentication service, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        return await service.LogoutAsync(PublicSessionAuthentication.ReadBearer(context.Request), ct) ? Results.NoContent() : Invalid();
    }

    private static IResult Invalid() => Results.Problem(statusCode: 401, title: "Invalid staff credentials or session.");
}
