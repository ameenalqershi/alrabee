using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using AlRabee.Api.Configuration;
using AlRabee.Application.Identity.Sessions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Authentication;

internal sealed class PublicSessionAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "PublicSession";
    public const string Policy = "ConfirmedPublicAccount";
    public const string WebScheme = "PublicWebSession";
    public const string WebPolicy = "ConfirmedPublicWebAccount";

    public static string? ReadBearer(HttpRequest request)
    {
        if (request.Headers.Authorization.Count != 1 ||
            !AuthenticationHeaderValue.TryParse(request.Headers.Authorization.ToString(), out var header) ||
            !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(header.Parameter))
            return null;
        return header.Parameter;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Context.RequestServices.GetRequiredService<IOptions<PublicSessionOptions>>().Value.Enabled)
            return AuthenticateResult.NoResult();
        if (Scheme.Name == WebScheme && (!Request.IsHttps || !Context.RequestServices.GetRequiredService<IOptions<WebSessionOptions>>().Value.Enabled))
            return AuthenticateResult.NoResult();
        var token = Scheme.Name == WebScheme ? Request.Cookies[WebSessionOptions.AccessCookie] : ReadBearer(Request);
        if (token is null)
            return AuthenticateResult.NoResult();

        var service = Context.RequestServices.GetRequiredService<PublicSessionService>();
        var session = await service.AuthenticateAsync(token, Context.RequestAborted);
        if (session is null || session.Kind is not ("Candidate" or "Employer"))
            return AuthenticateResult.Fail("Invalid public session.");

        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, session.UserId.ToString("D")),
            new Claim(ClaimTypes.Role, session.Kind),
            new Claim("session_id", session.SessionId.ToString("D")),
            new Claim("identity_scope", "public")
        ], Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.CacheControl = "no-store";
        if (Scheme.Name != WebScheme) Response.Headers.WWWAuthenticate = "Bearer";
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }
}
