using System.Globalization;
using iExam.Modules.Notifications.Application;
using iExam.Modules.Notifications.Domain;
using iExam.Modules.Results.Application;

namespace iExam.Hosts.Worker;

/// <summary>
/// Generates result-card PDFs for released results that don't have one yet, then queues the
/// "your result is available" notification (email + WhatsApp where a contact exists). Held results are
/// skipped until the Controller releases them (docs/06 §6). Idempotent: card generation is keyed on the
/// result revision, and notifications are only queued for newly generated cards.
/// </summary>
public sealed class ResultCardDrain(IServiceProvider services, ILogger<ResultCardDrain> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = services.CreateScope();
                var cards = scope.ServiceProvider.GetRequiredService<ResultCardService>();
                var notify = scope.ServiceProvider.GetRequiredService<NotificationService>();

                var generated = await cards.GeneratePendingAsync(batchSize: 100, stoppingToken);
                if (generated.Count == 0)
                {
                    continue;
                }

                foreach (var card in generated)
                {
                    var payload = string.Create(CultureInfo.InvariantCulture,
                        $$"""{"resultId":"{{card.ResultPublicId}}","outcome":{{card.Outcome}}}""");

                    if (!string.IsNullOrWhiteSpace(card.Email))
                    {
                        await notify.EnqueueAsync(NotificationChannel.Email, "result.released", card.Email, payload, stoppingToken);
                    }

                    if (!string.IsNullOrWhiteSpace(card.Mobile))
                    {
                        await notify.EnqueueAsync(NotificationChannel.WhatsApp, "result.released", card.Mobile, payload, stoppingToken);
                    }
                }

                logger.LogInformation("Generated {Count} result cards and queued notifications.", generated.Count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Result card drain failed; will retry next tick.");
            }
        }
    }
}
