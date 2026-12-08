using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Api.Contracts.V1;
using AlRabee.Application.Identity.Recovery;
using AlRabee.Infrastructure.Identity;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Endpoints;

internal static class PasswordRecoveryEndpoints
{
    public static IEndpointRouteBuilder MapPasswordRecoveryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/sessions/recovery").WithTags("Sessions")
            .AllowAnonymous().RequireRateLimiting(RegistrationRateLimits.SessionPolicy);
        group.MapPost("/request", RequestAsync).WithName("RequestPasswordRecovery")
            .Produces<RegistrationAcknowledgement>(202).ProducesProblem(400).ProducesProblem(429).ProducesProblem(503);
        group.MapPost("/complete", CompleteAsync).WithName("CompletePasswordRecovery")
            .Produces(204).ProducesProblem(400).ProducesProblem(429).ProducesProblem(503);
        return endpoints;
    }

    private static async Task<IResult> RequestAsync(ResendVerificationRequest request, HttpContext context,
        IOptions<PublicSessionOptions> sessions, IOptions<VerificationEmailOptions> email, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (!sessions.Value.Enabled || !email.Value.Enabled) return Results.Problem(statusCode: 503);
        if (await AccountCredentialLimit.CheckAsync(context, "recovery", request.Email, ct) is { } limited) return limited;
        await context.RequestServices.GetRequiredService<PasswordRecoveryService>().RequestAsync(request.Email, ct);
        return Results.Json(new RegistrationAcknowledgement("If eligible, recovery instructions will be sent."), statusCode: 202);
    }

    private static async Task<IResult> CompleteAsync(ConfirmEmailRequest request, HttpContext context,
        IOptions<PublicSessionOptions> sessions, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (!sessions.Value.Enabled) return Results.Problem(statusCode: 503);
        return await context.RequestServices.GetRequiredService<PasswordRecoveryService>().CompleteAsync(request.Token, request.Password, ct)
            ? Results.NoContent() : Results.Problem(statusCode: 400, title: "Recovery token or password is invalid.");
    }
}
