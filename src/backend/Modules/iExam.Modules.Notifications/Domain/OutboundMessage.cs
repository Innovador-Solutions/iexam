using iExam.SharedKernel.Domain;

namespace iExam.Modules.Notifications.Domain;

public enum NotificationChannel { Email = 0, WhatsApp = 1, Slip = 2 }
public enum MessageStatus { Pending = 0, Sent = 1, Failed = 2, Cancelled = 3 }

/// <summary>
/// A queued outbound notification (exam password, admit card, result, …). Dispatched asynchronously by the
/// Worker with retry/backoff, so a provider outage never blocks the business action that queued it (§28).
/// </summary>
public sealed class OutboundMessage : AggregateRoot, IAuditable
{
    public NotificationChannel Channel { get; set; }
    public required string TemplateCode { get; set; }
    public required string Recipient { get; set; }
    public string? PayloadJson { get; set; }
    public MessageStatus Status { get; set; } = MessageStatus.Pending;
    public int Attempts { get; set; }
    public DateTimeOffset? NextAttemptUtc { get; set; }
    public DateTimeOffset? SentAtUtc { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? LastError { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}
