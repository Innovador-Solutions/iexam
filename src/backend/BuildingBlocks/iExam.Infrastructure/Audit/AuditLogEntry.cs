namespace iExam.Infrastructure.Audit;

/// <summary>
/// Append-only audit record. Written in the same transaction as the change it describes. The application DB
/// principal is granted INSERT/SELECT only on the <c>aud</c> schema, so rows cannot be updated or deleted by
/// the app. A per-day hash chain (<see cref="PrevHash"/> -&gt; <see cref="Hash"/>) makes tampering evident.
/// </summary>
public sealed class AuditLogEntry
{
    public long Id { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
    public required string ActorType { get; set; }
    public long? ActorId { get; set; }
    public string? ActorRole { get; set; }
    public long? InstitutionId { get; set; }
    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public string? EntityPublicId { get; set; }
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public string? Reason { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? CorrelationId { get; set; }

    /// <summary>Hash of the previous entry in the same day-chain (hex). Empty for the first of the day.</summary>
    public string? PrevHash { get; set; }

    /// <summary>SHA-256 over this row's canonical content plus <see cref="PrevHash"/> (hex).</summary>
    public string? Hash { get; set; }
}
