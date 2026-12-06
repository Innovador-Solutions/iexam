using Dapper;

namespace iExam.Modules.Monitoring.Application;

// ---- DTOs (shape the operations dashboards consume; see docs/08 §monitoring) ----

/// <summary>One row of the live operational board: attempt progress for an in-flight examination.</summary>
public sealed record ExamLiveRow(
    Guid ExamPublicId, string Code, string Title, int Status,
    DateTimeOffset WindowOpensUtc, DateTimeOffset WindowClosesUtc,
    int Registered, int NotStarted, int InProgress, int Submitted, int AutoSubmitted,
    int Disqualified, int Scored);

/// <summary>Grade band tally for the results dashboard.</summary>
public sealed record GradeCount(string Grade, int Count);

/// <summary>Results analytics for a single examination.</summary>
public sealed record ResultsSummary(
    Guid ExamPublicId, int Total, int Pass, int Fail, int Absent, int Disqualified, int Withheld,
    int Released, int Pending, decimal? AveragePercent, decimal? HighestPercent, decimal? LowestPercent,
    IReadOnlyList<GradeCount> Grades);

/// <summary>Queue backlogs and stuck-work counters — the health panel / alerting source.</summary>
public sealed record SystemHealth(
    int OutboxPending, int OutboxStuck, int NotificationsPending, int NotificationsFailed,
    int ScoringBacklog, int UnsweptExpired, DateTimeOffset AsOfUtc);

/// <summary>
/// Read-only operational queries for the monitoring dashboards (Dapper; no writes). Every tenant-scoped
/// query takes an institution filter resolved server-side from the caller's scope — Board callers pass null
/// (see every institution), institution-scoped callers pass their id set. Pure SQL aggregation so the
/// dashboards stay cheap under load.
/// </summary>
public sealed partial class MonitoringQueries(MonitoringConnectionFactory connectionFactory)
{
    /// <summary>Examinations currently in a live window (Locked/Live/Suspended) with attempt progress.</summary>
    public async Task<IReadOnlyList<ExamLiveRow>> GetLiveAsync(IReadOnlyCollection<long>? institutionIds, CancellationToken ct)
    {
        // institutionIds == null => Board scope (all). Empty => no access (returns nothing).
        var (filter, param) = ToParams(BuildInstitutionFilter(institutionIds, "reg.InstitutionId"));

        await using var conn = await connectionFactory.OpenAsync(ct);
        var rows = await conn.QueryAsync<ExamLiveRow>(new CommandDefinition($"""
            SELECT e.PublicId AS ExamPublicId, e.Code, e.Title, e.Status,
                   e.WindowOpensUtc, e.WindowClosesUtc,
                   COUNT(reg.Id) AS Registered,
                   SUM(CASE WHEN a.Id IS NULL THEN 1 ELSE 0 END) AS NotStarted,
                   SUM(CASE WHEN a.Status = 0 THEN 1 ELSE 0 END) AS InProgress,
                   SUM(CASE WHEN a.Status = 1 THEN 1 ELSE 0 END) AS Submitted,
                   SUM(CASE WHEN a.Status = 2 THEN 1 ELSE 0 END) AS AutoSubmitted,
                   SUM(CASE WHEN a.Status = 3 THEN 1 ELSE 0 END) AS Disqualified,
                   SUM(CASE WHEN a.Status = 4 THEN 1 ELSE 0 END) AS Scored
            FROM exam.Examinations e
            JOIN reg.ExamRegistrations reg ON reg.ExaminationId = e.Id AND reg.Status = 1   -- Approved
            LEFT JOIN dlv.Attempts a ON a.RegistrationId = reg.Id
            WHERE e.Status IN (4, 5, 6){filter}                                              -- Locked, Live, Suspended
            GROUP BY e.PublicId, e.Code, e.Title, e.Status, e.WindowOpensUtc, e.WindowClosesUtc
            ORDER BY e.WindowOpensUtc
            """, param, cancellationToken: ct));
        return rows.ToList();
    }

    /// <summary>Results analytics for one examination (by its public id), honouring the caller's scope.</summary>
    public async Task<ResultsSummary?> GetResultsSummaryAsync(Guid examPublicId, IReadOnlyCollection<long>? institutionIds, CancellationToken ct)
    {
        var (filter, param) = ToParams(BuildInstitutionFilter(institutionIds, "r.InstitutionId"));
        var args = new DynamicParameters(param);
        args.Add("examPublicId", examPublicId);

        await using var conn = await connectionFactory.OpenAsync(ct);

        var head = await conn.QuerySingleOrDefaultAsync<ResultsHead>(new CommandDefinition($"""
            SELECT e.PublicId AS ExamPublicId,
                   COUNT(r.Id) AS Total,
                   SUM(CASE WHEN r.Outcome = 0 THEN 1 ELSE 0 END) AS Pass,
                   SUM(CASE WHEN r.Outcome = 1 THEN 1 ELSE 0 END) AS Fail,
                   SUM(CASE WHEN r.Outcome = 2 THEN 1 ELSE 0 END) AS Absent,
                   SUM(CASE WHEN r.Outcome = 3 THEN 1 ELSE 0 END) AS Disqualified,
                   SUM(CASE WHEN r.Outcome = 4 THEN 1 ELSE 0 END) AS Withheld,
                   SUM(CASE WHEN r.ReleaseStatus = 1 THEN 1 ELSE 0 END) AS Released,
                   SUM(CASE WHEN r.ReleaseStatus = 0 THEN 1 ELSE 0 END) AS Pending,
                   AVG(CAST(r.[Percent] AS decimal(9,2))) AS AveragePercent,
                   MAX(r.[Percent]) AS HighestPercent,
                   MIN(r.[Percent]) AS LowestPercent
            FROM exam.Examinations e
            LEFT JOIN res.Results r ON r.ExaminationId = e.Id AND r.IsCurrent = 1{filter}
            WHERE e.PublicId = @examPublicId
            GROUP BY e.PublicId
            """, args, cancellationToken: ct));

        if (head is null)
        {
            return null;
        }

        var grades = (await conn.QueryAsync<GradeCount>(new CommandDefinition($"""
            SELECT r.Grade AS Grade, COUNT(*) AS Count
            FROM res.Results r
            JOIN exam.Examinations e ON e.Id = r.ExaminationId
            WHERE e.PublicId = @examPublicId AND r.IsCurrent = 1 AND r.Grade IS NOT NULL{filter}
            GROUP BY r.Grade
            ORDER BY r.Grade
            """, args, cancellationToken: ct))).ToList();

        return new ResultsSummary(
            head.ExamPublicId, head.Total, head.Pass, head.Fail, head.Absent, head.Disqualified, head.Withheld,
            head.Released, head.Pending, head.AveragePercent, head.HighestPercent, head.LowestPercent, grades);
    }

    /// <summary>Board-level health snapshot: queue depths and stuck work. Not tenant-scoped (operations view).</summary>
    public async Task<SystemHealth> GetHealthAsync(CancellationToken ct)
    {
        await using var conn = await connectionFactory.OpenAsync(ct);
        var h = await conn.QuerySingleAsync<SystemHealthRow>(new CommandDefinition("""
            SELECT
              (SELECT COUNT(*) FROM cfg.OutboxMessages WHERE ProcessedAtUtc IS NULL) AS OutboxPending,
              (SELECT COUNT(*) FROM cfg.OutboxMessages WHERE ProcessedAtUtc IS NULL AND Attempts >= 5) AS OutboxStuck,
              (SELECT COUNT(*) FROM ntf.OutboundMessages WHERE Status = 0) AS NotificationsPending,
              (SELECT COUNT(*) FROM ntf.OutboundMessages WHERE Status = 2) AS NotificationsFailed,
              (SELECT COUNT(*) FROM dlv.Attempts a
                 WHERE a.Status IN (1,2,3)
                   AND NOT EXISTS (SELECT 1 FROM res.Results r WHERE r.AttemptId = a.Id AND r.IsCurrent = 1)) AS ScoringBacklog,
              (SELECT COUNT(*) FROM dlv.Attempts
                 WHERE Status = 0 AND DATEADD(SECOND, 10, DeadlineUtc) < SYSUTCDATETIME()) AS UnsweptExpired
            """, cancellationToken: ct));

        return new SystemHealth(h.OutboxPending, h.OutboxStuck, h.NotificationsPending, h.NotificationsFailed,
            h.ScoringBacklog, h.UnsweptExpired, DateTimeOffset.UtcNow);
    }

    // Pure, testable scope resolution. null id set => Board (no filter). Empty => deny-all. Otherwise an
    // IN (@instIds) fragment plus the id array to bind. Values are server-resolved longs, parameterised anyway.
    internal static (string Filter, long[]? Ids) BuildInstitutionFilter(IReadOnlyCollection<long>? institutionIds, string column)
    {
        if (institutionIds is null)
        {
            return (string.Empty, null);
        }

        if (institutionIds.Count == 0)
        {
            return (" AND 1 = 0", null);   // scoped caller with no institutions => no rows
        }

        return ($" AND {column} IN @instIds", institutionIds.ToArray());
    }

    private static (string Filter, DynamicParameters Param) ToParams((string Filter, long[]? Ids) spec)
    {
        var p = new DynamicParameters();
        if (spec.Ids is not null)
        {
            p.Add("instIds", spec.Ids);
        }

        return (spec.Filter, p);
    }

    private sealed record ResultsHead(
        Guid ExamPublicId, int Total, int Pass, int Fail, int Absent, int Disqualified, int Withheld,
        int Released, int Pending, decimal? AveragePercent, decimal? HighestPercent, decimal? LowestPercent);

    private sealed record SystemHealthRow(
        int OutboxPending, int OutboxStuck, int NotificationsPending, int NotificationsFailed,
        int ScoringBacklog, int UnsweptExpired);
}
