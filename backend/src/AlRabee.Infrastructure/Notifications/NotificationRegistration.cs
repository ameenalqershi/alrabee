using AlRabee.Application.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
namespace AlRabee.Infrastructure.Notifications;

public sealed class NotificationWorkerOptions
{
    public bool Enabled { get; init; }
    public int IntervalSeconds { get; init; } = 10;
    public int BatchSize { get; init; } = 25;
}
public static class NotificationRegistration
{
    public static IServiceCollection AddNotifications(this IServiceCollection services)
    {
        services.AddOptions<NotificationWorkerOptions>().BindConfiguration("NotificationWorker")
            .Validate(o => o.IntervalSeconds is >= 1 and <= 300 && o.BatchSize is >= 1 and <= 100, "Invalid notification worker bounds.")
            .ValidateOnStart();
        services.AddScoped<IUserNotifications, EfUserNotifications>();
        services.AddScoped<ApplicationNotificationDispatcher>();
        services.AddHostedService<NotificationWorker>();
        return services;
    }
}
internal sealed class NotificationWorker(IServiceScopeFactory scopes, IOptions<NotificationWorkerOptions> options,
    TimeProvider clock, ILogger<NotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds), clock);
        do
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            using var activity = AlRabee.Infrastructure.Operations.OperationsTelemetry.Activities.StartActivity("worker.notifications");
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<ApplicationNotificationDispatcher>();
                var i = 0;
                for (; i < options.Value.BatchSize && await service.DispatchOneAsync(stoppingToken); i++) { }
                AlRabee.Infrastructure.Operations.OperationsTelemetry.Record("notifications", "success", i, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception) { AlRabee.Infrastructure.Operations.OperationsTelemetry.Record("notifications", "failure", 0, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds); activity?.SetStatus(System.Diagnostics.ActivityStatusCode.Error); logger.LogWarning("Notification worker cycle failed; will retry on the next cycle."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
