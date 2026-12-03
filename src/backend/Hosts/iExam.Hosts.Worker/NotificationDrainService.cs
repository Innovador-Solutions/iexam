using iExam.Modules.Notifications.Application;
using iExam.Web.Observability;

namespace iExam.Hosts.Worker;

/// <summary>Drains the notification outbox every few seconds, dispatching due messages with retry/backoff.</summary>
public sealed class NotificationDrainService(IServiceProvider services, ILogger<NotificationDrainService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = services.CreateScope();
                var notify = scope.ServiceProvider.GetRequiredService<NotificationService>();
                var metrics = scope.ServiceProvider.GetRequiredService<IExamMetrics>();
                var sent = await notify.DispatchPendingAsync(batchSize: 100, stoppingToken);
                if (sent > 0)
                {
                    for (var i = 0; i < sent; i++)
                    {
                        metrics.NotificationSent("dispatched");
                    }

                    logger.LogInformation("Dispatched {Count} notifications.", sent);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Notification dispatch failed; will retry next tick.");
            }
        }
    }
}
