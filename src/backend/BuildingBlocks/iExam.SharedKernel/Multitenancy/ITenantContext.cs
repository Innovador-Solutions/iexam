namespace iExam.SharedKernel.Multitenancy;

/// <summary>
/// The caller's resolved tenant scope for the current request. Built server-side from the authenticated
/// principal's role assignments — never from a client-supplied tenant id. Consumed by EF Core query
/// filters and the SQL Server Row-Level Security session context.
/// </summary>
public interface ITenantContext
{
    /// <summary>True for Board/platform-scoped callers that may see every institution (subject to permission).</summary>
    bool IsBoardScope { get; }

    /// <summary>Institution ids the caller may access. Empty when <see cref="IsBoardScope"/> is true.</summary>
    IReadOnlySet<long> InstitutionIds { get; }

    /// <summary>Campus ids the caller is restricted to, when any role narrows below institution level.</summary>
    IReadOnlySet<long> CampusIds { get; }

    /// <summary>True when the caller is restricted to specific campuses (not the whole institution).</summary>
    bool IsCampusRestricted { get; }

    /// <summary>The authenticated subject id (user or platform admin), when present.</summary>
    long? SubjectId { get; }
}

/// <summary>A context with no tenant access — the safe default before authentication resolves one.</summary>
public sealed class EmptyTenantContext : ITenantContext
{
    public static readonly EmptyTenantContext Instance = new();
    private EmptyTenantContext() { }

    public bool IsBoardScope => false;
    public IReadOnlySet<long> InstitutionIds { get; } = new HashSet<long>();
    public IReadOnlySet<long> CampusIds { get; } = new HashSet<long>();
    public bool IsCampusRestricted => false;
    public long? SubjectId => null;
}
