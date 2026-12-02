using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using iExam.Infrastructure.Execution;
using iExam.Infrastructure.Persistence;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Infrastructure.Audit;

/// <summary>
/// Default <see cref="IAuditWriter"/>. Stages an <see cref="AuditLogEntry"/> on the current context and
/// links it into a per-day hash chain (PrevHash -&gt; Hash) for tamper evidence. The chain head is the
/// most recently inserted row; a verification job can re-walk rows ordered by Id to detect any break.
/// </summary>
public sealed class AuditWriter(AppDbContext context, IExecutionContext execution, IClock clock) : IAuditWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private string? _lastHashThisUnitOfWork;

    public void Write(
        string action,
        string entityType,
        string? entityPublicId = null,
        object? before = null,
        object? after = null,
        string? reason = null)
    {
        var now = clock.UtcNow;

        // Chain head: the hash carried by the most recent entry already staged in this unit of work, else
        // the latest persisted entry's hash. (Day boundary resets the chain to empty.)
        var prevHash = _lastHashThisUnitOfWork
            ?? context.AuditLog
                .Where(a => a.OccurredAtUtc >= now.Date && a.Hash != null)
                .OrderByDescending(a => a.Id)
                .Select(a => a.Hash)
                .FirstOrDefault()
            ?? string.Empty;

        var entry = new AuditLogEntry
        {
            OccurredAtUtc = now,
            ActorType = execution.ActorType.ToString(),
            ActorId = execution.ActorId,
            ActorRole = execution.ActorRole,
            InstitutionId = execution.InstitutionId,
            Action = action,
            EntityType = entityType,
            EntityPublicId = entityPublicId,
            BeforeJson = before is null ? null : JsonSerializer.Serialize(before, before.GetType(), JsonOptions),
            AfterJson = after is null ? null : JsonSerializer.Serialize(after, after.GetType(), JsonOptions),
            Reason = reason,
            IpAddress = execution.IpAddress,
            UserAgent = execution.UserAgent,
            CorrelationId = execution.CorrelationId,
            PrevHash = prevHash
        };

        entry.Hash = ComputeHash(entry);
        _lastHashThisUnitOfWork = entry.Hash;
        context.AuditLog.Add(entry);
    }

    private static string ComputeHash(AuditLogEntry e)
    {
        var canonical = string.Join('\u001f',
            e.OccurredAtUtc.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            e.ActorType, e.ActorId?.ToString(CultureInfo.InvariantCulture), e.ActorRole,
            e.InstitutionId?.ToString(CultureInfo.InvariantCulture),
            e.Action, e.EntityType, e.EntityPublicId, e.BeforeJson, e.AfterJson, e.Reason,
            e.CorrelationId, e.PrevHash);

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexStringLower(bytes);
    }
}
