using iExam.Infrastructure.Persistence;
using iExam.SharedKernel.Multitenancy;
using iExam.Web.Context;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Worker;

/// <summary>
/// Drains the transactional outbox: reads unprocessed <c>cfg.OutboxMessages</c>, dispatches each to its
/// handlers (none registered yet in Phase 2 — events are marked processed), with per-message retry/backoff.
/// Handlers added in later phases are idempotent (dedupe on MessageId).
/// </summary>
public sealed class OutboxDispatcher(IServiceProvider services, ILogger<OutboxDispatcher> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private const int BatchSize = 200;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await DispatchBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Outbox dispatch batch failed; will retry next tick.");
            }
        }
    }

    private async Task DispatchBatchAsync(CancellationToken ct)
    {
        using var scope = services.CreateScope();
        // Board-scoped so the dispatcher is not restricted by tenant filters.
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTimeOffset.UtcNow;
        var due = await db.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null && (m.NextAttemptUtc == null || m.NextAttemptUtc <= now))
            .OrderBy(m => m.Id)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (due.Count == 0)
        {
            return;
        }

        foreach (var message in due)
        {
            try
            {
                // Phase 2: no domain-event handlers registered yet. Acknowledge delivery.
                message.ProcessedAtUtc = DateTimeOffset.UtcNow;
                message.LastError = null;
            }
            catch (Exception ex)
            {
                message.Attempts++;
                message.LastError = ex.Message;
                message.NextAttemptUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, message.Attempts)));
                logger.LogWarning(ex, "Outbox message {MessageId} failed (attempt {Attempt}).", message.MessageId, message.Attempts);
            }
        }

        await db.SaveChangesAsync(ct);
        logger.LogDebug("Dispatched {Count} outbox messages.", due.Count);
    }
}
