using Microsoft.AspNetCore.Diagnostics;

namespace AlRabee.Api.Errors;

internal sealed class GlobalExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // Expected cancellations must not be converted into a successful response.
        if (httpContext.RequestAborted.IsCancellationRequested)
            return false;

        await Results.Problem(
            statusCode: StatusCodes.Status500InternalServerError,
            title: "An unexpected error occurred.")
            .ExecuteAsync(httpContext);
        return true;
    }
}
