namespace iExam.Infrastructure.Outbox;

/// <summary>
/// A domain event captured in the same transaction as the state change that raised it (transactional outbox).
/// The Worker polls unprocessed rows and dispatches them at-least-once; handlers dedupe on <see cref="Id"/>.
/// </summary>
public sealed class OutboxMessage
{
    public long Id { get; set; }
    public Guid MessageId { get; set; } = Guid.CreateVersion7();
    public required string Type { get; set; }
    public required string Payload { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
    public DateTimeOffset? ProcessedAtUtc { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? NextAttemptUtc { get; set; }
    public string? LastError { get; set; }
    public string? CorrelationId { get; set; }
}
