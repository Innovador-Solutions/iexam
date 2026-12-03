namespace iExam.SharedKernel.Domain;

/// <summary>
/// A fact that has happened inside an aggregate. Serialized into the outbox in the same transaction as the
/// state change, then dispatched asynchronously by the Worker (at-least-once, idempotent handlers).
/// </summary>
public interface IDomainEvent
{
    /// <summary>Unique id used for handler-side deduplication.</summary>
    Guid EventId => Guid.CreateVersion7();

    /// <summary>Stable event name stored in the outbox (e.g. "exam.result.calculated").</summary>
    string EventType { get; }
}
