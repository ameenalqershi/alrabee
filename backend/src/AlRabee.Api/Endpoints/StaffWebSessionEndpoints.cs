using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Api.Contracts.V1;
using AlRabee.Application.Authorization;
using Microsoft.AspNetCore.Antiforgery;

namespace AlRabee.Api.Endpoints;

internal static class StaffWebSessionEndpoints
{
    public static IEndpointRouteBuilder MapStaffWebSessionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/staff/web/sessions").WithTags("StaffWebSessions");
        group.MapGet("/csrf", Csrf).AllowAnonymous().WithName("GetStaffWebCsrf").Produces<CsrfResponse>().ProducesProblem(503);
        group.MapPost("/login", Login).AllowAnonymous().RequireRateLimiting(RegistrationRateLimits.SessionPolicy)
            .WithName("LoginStaffWeb").Produces<StaffSessionResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(429).ProducesProblem(503);
        group.MapGet("/current", Current).RequireAuthorization(StaffAuthenticationHandler.WebPolicy)
            .WithName("GetCurrentStaffWebSession").Produces<StaffSessionResponse>().ProducesProblem(401);
        group.MapPost("/logout", Logout).AllowAnonymous().WithName("LogoutStaffWeb").Produces(204).ProducesProblem(400).ProducesProblem(503);
        return endpoints;
    }

    private static async Task<IResult> Csrf(HttpContext context, IAntiforgery antiforgery)
    {
        if (!StaffWebBoundary.Available(context)) return Results.Problem(statusCode: 503);
        await StaffWebBoundary.LoadIdentity(context);
        return Results.Ok(new CsrfResponse(antiforgery.GetAndStoreTokens(context).RequestToken!));
    }

    private static async Task<IResult> Login(StaffLoginRequest request, HttpContext context, IAntiforgery antiforgery, CancellationToken ct)
    {
        if (!StaffWebBoundary.Available(context)) return Results.Problem(statusCode: 503);
        if (!await StaffWebBoundary.ValidateMutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        if (await AccountCredentialLimit.CheckAsync(context, "staff-login", request.Email?.Trim(), ct) is { } limited) return limited;
        var service = context.RequestServices.GetRequiredService<IStaffAuthentication>();
        var grant = await service.LoginAsync(request.Email, request.Password, request.Code, ct);
        if (grant is null) return Results.Problem(statusCode: 401, title: "Invalid staff credentials or session.");
        if (context.Request.Cookies[StaffAuthenticationOptions.AccessCookie] is { } previous && previous != grant.AccessToken)
            await service.LogoutAsync(previous, ct);
        context.Response.Cookies.Append(StaffAuthenticationOptions.AccessCookie, grant.AccessToken, StaffWebBoundary.Cookie(grant.Identity.ExpiresAt));
        return Results.Ok(StaffSessionResponse.From(grant.Identity));
    }

    private static async Task<IResult> Current(HttpContext context, IStaffAuthentication service, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        var staff = await service.AuthenticateAsync(context.Request.Cookies[StaffAuthenticationOptions.AccessCookie], ct);
        return staff is null ? Results.Problem(statusCode: 401) : Results.Ok(StaffSessionResponse.From(staff));
    }

    private static async Task<IResult> Logout(HttpContext context, IAntiforgery antiforgery, CancellationToken ct)
    {
        if (!StaffWebBoundary.Available(context)) return Results.Problem(statusCode: 503);
        if (!await StaffWebBoundary.ValidateMutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        await context.RequestServices.GetRequiredService<IStaffAuthentication>()
            .LogoutAsync(context.Request.Cookies[StaffAuthenticationOptions.AccessCookie], ct);
        context.Response.Cookies.Delete(StaffAuthenticationOptions.AccessCookie, StaffWebBoundary.Cookie());
        return Results.NoContent();
    }
}
