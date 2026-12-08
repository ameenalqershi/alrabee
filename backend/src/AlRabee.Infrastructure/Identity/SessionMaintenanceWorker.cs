using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AlRabee.Infrastructure.Identity;

/// <summary>Opt-in bounded cleanup; each execution owns a new dependency scope.</summary>
internal sealed class SessionMaintenanceWorker(IServiceScopeFactory scopes, IOptions<SessionMaintenanceOptions> options,
    TimeProvider clock, ILogger<SessionMaintenanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.IntervalMinutes), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<SessionRetentionService>()
                    .PurgeExpiredAsync(clock.GetUtcNow(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception)
            {
                logger.LogWarning("Session maintenance failed; a later cycle may retry.");
            }
        }
    }
}
