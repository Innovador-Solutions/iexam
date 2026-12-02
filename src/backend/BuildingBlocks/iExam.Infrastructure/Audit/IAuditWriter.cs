namespace iExam.Infrastructure.Audit;

/// <summary>
/// Records a domain action in the audit log, in the caller's current unit of work (the entry is persisted
/// when the caller calls SaveChanges, so it shares the business transaction). Every security-sensitive
/// action in the system funnels through here.
/// </summary>
public interface IAuditWriter
{
    void Write(
        string action,
        string entityType,
        string? entityPublicId = null,
        object? before = null,
        object? after = null,
        string? reason = null);
}
