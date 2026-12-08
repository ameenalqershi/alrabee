using System.Security.Claims;
using System.Text.Encodings.Web;
using AlRabee.Api.Configuration;
using AlRabee.Application.Authorization;
using AlRabee.Domain.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Authentication;

internal sealed class StaffAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "StaffMfa";
    public const string Policy = "VerifiedStaff";

    public static string PermissionPolicy(StaffPermission permission) => "StaffPermission:" + permission;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps || !Context.RequestServices.GetRequiredService<IOptions<StaffAuthenticationOptions>>().Value.Enabled)
            return AuthenticateResult.NoResult();
        var token = PublicSessionAuthentication.ReadBearer(Request);
        if (token is null || !token.StartsWith("s_", StringComparison.Ordinal)) return AuthenticateResult.NoResult();
        var staff = await Context.RequestServices.GetRequiredService<IStaffAuthentication>().AuthenticateAsync(token, Context.RequestAborted);
        if (staff is null) return AuthenticateResult.Fail("Invalid staff session.");
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, staff.UserId.ToString("D")),
            new("session_id", staff.SessionId.ToString("D")),
            new("identity_scope", "staff"),
            new("staff_mfa", "verified")
        };
        claims.AddRange(staff.Permissions.Where(x => Enum.IsDefined(x)).Select(x => new Claim("staff_permission", x.ToString())));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName)), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.WWWAuthenticate = "Bearer";
        Response.StatusCode = 401;
        return Task.CompletedTask;
    }
}
