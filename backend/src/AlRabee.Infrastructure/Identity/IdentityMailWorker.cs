using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AlRabee.Infrastructure.Identity;

internal sealed class IdentityMailWorker(IServiceScopeFactory scopes, IOptions<VerificationEmailOptions> options,
    TimeProvider clock, ILogger<IdentityMailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            using var activity = AlRabee.Infrastructure.Operations.OperationsTelemetry.Activities.StartActivity("worker.identity-mail");
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<IdentityMailDispatcher>();
                var count = 0;
                for (var batch = 0; batch < 8; batch++)
                {
                    var verification = await dispatcher.DispatchOneAsync(false, stoppingToken);
                    var recovery = await dispatcher.DispatchOneAsync(true, stoppingToken);
                    if (!verification && !recovery) break;
                    count += (verification ? 1 : 0) + (recovery ? 1 : 0);
                }
                AlRabee.Infrastructure.Operations.OperationsTelemetry.Record("identity-mail", "success", count, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception)
            {
                activity?.SetStatus(System.Diagnostics.ActivityStatusCode.Error);
                AlRabee.Infrastructure.Operations.OperationsTelemetry.Record("identity-mail", "failure", 0, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                logger.LogWarning("Identity mail worker failed; a later cycle may retry.");
            }
        }
    }
}
