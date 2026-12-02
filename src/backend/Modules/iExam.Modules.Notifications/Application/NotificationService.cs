using iExam.Infrastructure.Persistence;
using iExam.Modules.Notifications.Domain;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace iExam.Modules.Notifications.Application;

public sealed record SendResult(bool Success, string? ProviderMessageId, string? Error);

/// <summary>A channel transport. Production registers one per channel (ACS/SMTP, Meta WhatsApp); dev logs.</summary>
public interface INotificationSender
{
    bool Handles(NotificationChannel channel);
    Task<SendResult> SendAsync(OutboundMessage message, CancellationToken ct = default);
}

/// <summary>Development sender: records the message to the log and reports success. Never used in production.</summary>
public sealed class LoggingNotificationSender(ILogger<LoggingNotificationSender> logger) : INotificationSender
{
    public bool Handles(NotificationChannel channel) => true;

    public Task<SendResult> SendAsync(OutboundMessage message, CancellationToken ct = default)
    {
        logger.LogInformation("[dev-notify] {Channel} to {Recipient} template {Template}",
            message.Channel, message.Recipient, message.TemplateCode);
        return Task.FromResult(new SendResult(true, $"dev-{Guid.CreateVersion7():n}", null));
    }
}

/// <summary>Enqueues notifications and drains the pending queue (called by the Worker).</summary>
public sealed class NotificationService(AppDbContext db, IClock clock, IEnumerable<INotificationSender> senders)
{
    public async Task<Guid> EnqueueAsync(
        NotificationChannel channel, string templateCode, string recipient, string? payloadJson, CancellationToken ct = default)
    {
        var message = new OutboundMessage
        {
            Channel = channel,
            TemplateCode = templateCode,
            Recipient = recipient,
            PayloadJson = payloadJson,
            Status = MessageStatus.Pending,
            CreatedAtUtc = clock.UtcNow
        };
        db.Add(message);
        await db.SaveChangesAsync(ct);
        return message.PublicId;
    }

    /// <summary>Dispatches a batch of due pending messages. Returns the number sent. Idempotent and retry-safe.</summary>
    public async Task<int> DispatchPendingAsync(int batchSize = 100, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var due = await db.Set<OutboundMessage>()
            .Where(m => m.Status == MessageStatus.Pending && (m.NextAttemptUtc == null || m.NextAttemptUtc <= now))
            .OrderBy(m => m.Id).Take(batchSize).ToListAsync(ct);

        var sent = 0;
        foreach (var message in due)
        {
            var sender = senders.FirstOrDefault(s => s.Handles(message.Channel));
            message.Attempts++;
            if (sender is null)
            {
                message.Status = MessageStatus.Failed;
                message.LastError = "No sender registered for channel.";
                continue;
            }

            try
            {
                var result = await sender.SendAsync(message, ct);
                if (result.Success)
                {
                    message.Status = MessageStatus.Sent;
                    message.SentAtUtc = clock.UtcNow;
                    message.ProviderMessageId = result.ProviderMessageId;
                    message.LastError = null;
                    sent++;
                }
                else
                {
                    Backoff(message, result.Error);
                }
            }
            catch (Exception ex)
            {
                Backoff(message, ex.Message);
            }
        }

        await db.SaveChangesAsync(ct);
        return sent;
    }

    private void Backoff(OutboundMessage message, string? error)
    {
        message.LastError = error;
        if (message.Attempts >= 6)
        {
            message.Status = MessageStatus.Failed;
        }
        else
        {
            message.NextAttemptUtc = clock.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, message.Attempts)));
        }
    }
}
