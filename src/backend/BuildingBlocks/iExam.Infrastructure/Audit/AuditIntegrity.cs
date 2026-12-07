using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace iExam.Infrastructure.Audit;

/// <summary>
/// Canonical hashing for the tamper-evident audit chain, shared by <see cref="AuditWriter"/> (which links
/// each new entry) and by the Super Admin console's integrity check (which re-walks persisted rows). Keeping
/// one implementation means the verifier can never drift from the writer.
/// </summary>
public static class AuditIntegrity
{
    /// <summary>Recomputes the SHA-256 hash of an entry from its canonical field projection.</summary>
    public static string Compute(AuditLogEntry e)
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

    /// <summary>
    /// Verifies a run of entries ordered by Id (oldest first). Each entry's stored hash must equal the
    /// recomputed hash, and its PrevHash must equal the previous entry's hash (within the same UTC day, the
    /// boundary at which the writer resets the chain to empty). Returns the first break found, if any.
    /// </summary>
    public static AuditVerifyResult Verify(IReadOnlyList<AuditLogEntry> orderedByIdAscending)
    {
        string? prevHash = null;
        DateOnly? prevDay = null;

        foreach (var e in orderedByIdAscending)
        {
            var day = DateOnly.FromDateTime(e.OccurredAtUtc.UtcDateTime);
            var expectedPrev = day == prevDay ? (prevHash ?? string.Empty) : string.Empty;

            if ((e.PrevHash ?? string.Empty) != expectedPrev)
            {
                return AuditVerifyResult.Broken(e.Id, "chain-link", $"PrevHash does not match the prior entry on {day:yyyy-MM-dd}.");
            }

            var recomputed = Compute(e);
            if (!string.Equals(recomputed, e.Hash, StringComparison.Ordinal))
            {
                return AuditVerifyResult.Broken(e.Id, "content", "Stored hash does not match recomputed content hash.");
            }

            prevHash = e.Hash;
            prevDay = day;
        }

        return AuditVerifyResult.Ok(orderedByIdAscending.Count);
    }
}

/// <summary>Outcome of an audit-chain integrity check.</summary>
public sealed record AuditVerifyResult(bool Intact, int Checked, long? BrokenAtId, string? Kind, string? Detail)
{
    public static AuditVerifyResult Ok(int count) => new(true, count, null, null, null);
    public static AuditVerifyResult Broken(long id, string kind, string detail) => new(false, 0, id, kind, detail);
}
