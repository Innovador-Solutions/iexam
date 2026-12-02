namespace iExam.Infrastructure.Persistence.Platform;

/// <summary>Stored result of a mutating request keyed by its <c>Idempotency-Key</c> header, so retries are safe.</summary>
public sealed class IdempotencyRecord
{
    public long Id { get; set; }
    public required string Key { get; set; }
    public required string Endpoint { get; set; }
    public long? ActorId { get; set; }
    public int StatusCode { get; set; }
    public string? ResponseJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
}
