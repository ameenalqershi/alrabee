using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Notifications;
using Microsoft.AspNetCore.Antiforgery;

namespace AlRabee.Api.Endpoints;

internal static class NotificationEndpoints
{
    public sealed record ReadInput(bool? Read);
    public sealed record PreferencesInput(bool? ApplicationStatusUpdates);
    public static IEndpointRouteBuilder MapNotifications(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var group = endpoints.MapGroup(web ? "/api/v1/web/notifications" : "/api/v1/notifications")
                .WithTags("Notifications").RequireAuthorization(web ? PublicSessionAuthentication.WebPolicy : PublicSessionAuthentication.Policy);
            group.MapGet("", List).WithName("List" + suffix + "Notifications").Produces<NotificationPage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
            group.MapPut("/{id:guid}/read", Mark).WithName("Mark" + suffix + "Notification").Produces(204).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            group.MapGet("/preferences", Preferences).WithName("Read" + suffix + "NotificationPreferences").Produces<NotificationPreferences>().ProducesProblem(401).ProducesProblem(403);
            group.MapPut("/preferences", SetPreferences).WithName("Save" + suffix + "NotificationPreferences").Produces(204).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
        }
        return endpoints;
    }
    private static (Guid User, Guid Session) Identity(HttpContext c)
    {
        c.Response.Headers.CacheControl = "no-store";
        return (Guid.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(c.User.FindFirstValue("session_id")!));
    }
    private static async Task<IResult> List(bool? unreadOnly, DateTimeOffset? before, Guid? beforeId, int? limit, HttpContext c, IUserNotifications service, CancellationToken ct)
    {
        var (user, session) = Identity(c);
        if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var size = limit ?? 20;
        if (size is < 1 or > 50 || before.HasValue != beforeId.HasValue || beforeId == Guid.Empty) return Results.Problem(statusCode: 400);
        var page = await service.ListAsync(user, session, unreadOnly ?? false, before?.ToUniversalTime(), beforeId, size, ct);
        return page is null ? Results.Problem(statusCode: 403) : Results.Ok(page);
    }
    private static async Task<IResult> Mark(Guid id, ReadInput input, HttpContext c, IUserNotifications service, IAntiforgery antiforgery, CancellationToken ct)
    {
        var (user, session) = Identity(c);
        if (id == Guid.Empty || input.Read is null || !await SavedJobEndpoints.ValidMutation(c, antiforgery)) return Results.Problem(statusCode: 400);
        return Response(await service.MarkAsync(user, session, id, input.Read.Value, ct));
    }
    private static async Task<IResult> Preferences(HttpContext c, IUserNotifications service, CancellationToken ct)
    {
        var (user, session) = Identity(c);
        if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var prefs = await service.PreferencesAsync(user, session, ct);
        return prefs is null ? Results.Problem(statusCode: 403) : Results.Ok(prefs);
    }
    private static async Task<IResult> SetPreferences(PreferencesInput input, HttpContext c, IUserNotifications service, IAntiforgery antiforgery, CancellationToken ct)
    {
        var (user, session) = Identity(c);
        if (input.ApplicationStatusUpdates is null || !await SavedJobEndpoints.ValidMutation(c, antiforgery)) return Results.Problem(statusCode: 400);
        return Response(await service.SetPreferencesAsync(user, session, input.ApplicationStatusUpdates.Value, ct));
    }
    private static IResult Response(NotificationOutcome outcome) => outcome switch
    {
        NotificationOutcome.Success => Results.NoContent(),
        NotificationOutcome.NotFound => Results.Problem(statusCode: 404),
        _ => Results.Problem(statusCode: 403)
    };
}
