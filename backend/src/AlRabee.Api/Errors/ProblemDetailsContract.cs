using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AlRabee.Api.Errors;

internal static class ProblemDetailsContract
{
    public static void Apply(HttpContext context, ProblemDetails problem)
    {
        problem.Extensions.TryAdd("code", CodeFor(problem.Status ?? context.Response.StatusCode));
        problem.Extensions.TryAdd("traceId", Activity.Current?.Id ?? context.TraceIdentifier);
    }

    private static string CodeFor(int status) => status switch
    {
        400 => "http.bad_request",
        401 => "auth.unauthorized",
        403 => "auth.forbidden",
        404 => "http.not_found",
        405 => "http.method_not_allowed",
        409 => "http.conflict",
        422 => "http.unprocessable",
        429 => "http.rate_limited",
        500 => "server.unexpected",
        503 => "server.unavailable",
        _ => "http.error"
    };
}
