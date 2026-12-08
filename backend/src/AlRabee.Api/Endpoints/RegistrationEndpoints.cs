using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Api.Contracts.V1;
using AlRabee.Application.Identity;
using AlRabee.Infrastructure.Identity;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Endpoints;

internal static class RegistrationEndpoints
{
    private static readonly RegistrationAcknowledgement Acknowledgement =
        new("If eligible, verification instructions will be sent.");

    public static IEndpointRouteBuilder MapRegistrationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/accounts").WithTags("Accounts")
            .RequireRateLimiting(RegistrationRateLimits.Policy);
        group.MapPost("/register", RegisterAsync).WithName("RegisterAccount")
            .Produces<RegistrationAcknowledgement>(202).ProducesProblem(400).ProducesProblem(429).ProducesProblem(503);
        group.MapPost("/confirm-email", ConfirmAsync).WithName("ConfirmEmail")
            .Produces(204).ProducesProblem(400).ProducesProblem(429).ProducesProblem(503);
        group.MapPost("/resend-verification", ResendAsync).WithName("ResendVerification")
            .Produces<RegistrationAcknowledgement>(202).ProducesProblem(429).ProducesProblem(503);
        return endpoints;
    }

    private static async Task<IResult> RegisterAsync(RegisterAccountRequest request, HttpContext context,
        IOptions<VerificationEmailOptions> options, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
            return Unavailable();
        if (await AccountCredentialLimit.CheckAsync(context, "verification", request.Email, cancellationToken) is { } limited) return limited;
        var service = context.RequestServices.GetRequiredService<RegistrationService>();
        var result = await service.RegisterAsync(request.Email, request.DisplayName, request.AccountKind,
            request.Password, cancellationToken);
        if (result.IsFailure)
            return Results.Problem(statusCode: 400, title: result.Error.Message,
                extensions: new Dictionary<string, object?> { ["code"] = result.Error.Code });
        if (result.Value.DeliveryToken is { } token)
        {
            var sender = context.RequestServices.GetRequiredService<IVerificationEmailSender>();
            await sender.TrySendAsync(request.Email!.Trim(' '), token, cancellationToken);
        }
        // Same public acknowledgement for duplicate, newly created, or SMTP delivery failure.
        return Results.Json(Acknowledgement, statusCode: 202);
    }

    private static async Task<IResult> ConfirmAsync(ConfirmEmailRequest request, HttpContext context,
        IOptions<VerificationEmailOptions> options, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
            return Unavailable();
        var service = context.RequestServices.GetRequiredService<ConfirmEmailService>();
        return await service.ConfirmAsync(request.Token, request.Password, cancellationToken)
            ? Results.NoContent()
            : Results.Problem(statusCode: 400, title: "Verification token or password is invalid.",
                extensions: new Dictionary<string, object?> { ["code"] = "verification.invalid_token" });
    }

    private static async Task<IResult> ResendAsync(ResendVerificationRequest request, HttpContext context,
        IOptions<VerificationEmailOptions> options, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
            return Unavailable();
        if (await AccountCredentialLimit.CheckAsync(context, "verification", request.Email, cancellationToken) is { } limited) return limited;
        var service = context.RequestServices.GetRequiredService<ResendVerificationService>();
        var delivery = await service.ResendAsync(request.Email, cancellationToken);
        if (delivery is not null)
            await context.RequestServices.GetRequiredService<IVerificationEmailSender>()
                .TrySendAsync(delivery.Email, delivery.Token, cancellationToken);
        return Results.Json(Acknowledgement, statusCode: 202);
    }

    private static IResult Unavailable() => Results.Problem(statusCode: 503, title: "Registration is unavailable.");
}
