using Dapper;

namespace iExam.Modules.Monitoring.Application;

// ---- DTOs for the exam-operations console (credentials / admit cards / attendance) and the live controller ----

/// <summary>One candidate's operational readiness for an examination: credential, admit card and attendance.</summary>
public sealed record OperationsRow(
    Guid RegistrationPublicId, string StudentNo, string FullName, string RegistrationStatus, int AttemptNo,
    bool CredentialIssued, bool CredentialRetrievable, DateTimeOffset? CredentialExpiresUtc,
    bool AdmitCardIssued, Guid? AdmitCardPublicId,
    string AttendanceStatus);

/// <summary>One candidate's live attempt state, for the exam controller (extend / reopen / disqualify).</summary>
public sealed record LiveCandidateRow(
    Guid RegistrationPublicId, Guid? AttemptPublicId, string StudentNo, string FullName, string InstitutionName,
    string AttemptStatus, DateTimeOffset? StartedAtUtc, DateTimeOffset? DeadlineUtc, DateTimeOffset? SubmittedAtUtc,
    string AttendanceStatus);

public sealed partial class MonitoringQueries
{
    /// <summary>
    /// Per-candidate operational readiness for an examination: whether a credential is issued (and still
    /// retrievable for a reprint), whether an admit card exists, and the attendance state. Tenant-scoped —
    /// Board sees all institutions, an institution-scoped caller only its own.
    /// </summary>
    public async Task<IReadOnlyList<OperationsRow>> GetOperationsAsync(
        Guid examPublicId, IReadOnlyCollection<long>? institutionIds, CancellationToken ct)
    {
        var (filter, ids) = BuildInstitutionFilter(institutionIds, "reg.InstitutionId");
        var args = new DynamicParameters();
        args.Add("examPublicId", examPublicId);
        if (ids is not null)
        {
            args.Add("instIds", ids);
        }

        await using var conn = await connectionFactory.OpenAsync(ct);
        var rows = await conn.QueryAsync<OperationsRow>(new CommandDefinition($"""
            SELECT reg.PublicId               AS RegistrationPublicId,
                   s.StudentNo                AS StudentNo,
                   s.FullName                 AS FullName,
                   CASE reg.Status WHEN 0 THEN 'Submitted' WHEN 1 THEN 'Approved' WHEN 2 THEN 'Rejected'
                                   WHEN 3 THEN 'Cancelled' WHEN 4 THEN 'Withdrawn' ELSE 'Unknown' END AS RegistrationStatus,
                   reg.AttemptNo              AS AttemptNo,
                   CAST(CASE WHEN c.Id IS NOT NULL THEN 1 ELSE 0 END AS bit)                           AS CredentialIssued,
                   CAST(CASE WHEN c.SecretEnc IS NOT NULL AND c.ExpiresUtc > SYSUTCDATETIME()
                             THEN 1 ELSE 0 END AS bit)                                                 AS CredentialRetrievable,
                   c.ExpiresUtc               AS CredentialExpiresUtc,
                   CAST(CASE WHEN ac.Id IS NOT NULL THEN 1 ELSE 0 END AS bit)                          AS AdmitCardIssued,
                   ac.PublicId                AS AdmitCardPublicId,
                   CASE ISNULL(att.Status, 0) WHEN 1 THEN 'Present' WHEN 2 THEN 'Absent'
                                              WHEN 3 THEN 'Disqualified' ELSE 'NotMarked' END          AS AttendanceStatus
            FROM exam.Examinations e
            JOIN reg.ExamRegistrations reg ON reg.ExaminationId = e.Id
            JOIN reg.Students s            ON s.Id = reg.StudentId
            OUTER APPLY (
                SELECT TOP 1 cc.Id, cc.SecretEnc, cc.ExpiresUtc
                FROM reg.ExamCredentials cc
                WHERE cc.RegistrationId = reg.Id AND cc.Status = 0
                ORDER BY cc.Id DESC) c
            OUTER APPLY (
                SELECT TOP 1 a.Id, a.PublicId
                FROM reg.AdmitCards a
                WHERE a.RegistrationId = reg.Id AND a.Status <> 3
                ORDER BY a.Version DESC) ac
            LEFT JOIN reg.Attendance att ON att.RegistrationId = reg.Id
            WHERE e.PublicId = @examPublicId{filter}
            ORDER BY s.StudentNo
            """, args, cancellationToken: ct));
        return rows.ToList();
    }

    /// <summary>
    /// Per-candidate live attempt state for one examination — the controller's working set. Only approved
    /// registrations; the attempt (if any) is the latest. Tenant-scoped like the rest of the dashboards.
    /// </summary>
    public async Task<IReadOnlyList<LiveCandidateRow>> GetLiveCandidatesAsync(
        Guid examPublicId, IReadOnlyCollection<long>? institutionIds, CancellationToken ct)
    {
        var (filter, ids) = BuildInstitutionFilter(institutionIds, "reg.InstitutionId");
        var args = new DynamicParameters();
        args.Add("examPublicId", examPublicId);
        if (ids is not null)
        {
            args.Add("instIds", ids);
        }

        await using var conn = await connectionFactory.OpenAsync(ct);
        var rows = await conn.QueryAsync<LiveCandidateRow>(new CommandDefinition($"""
            SELECT reg.PublicId   AS RegistrationPublicId,
                   a.PublicId     AS AttemptPublicId,
                   s.StudentNo    AS StudentNo,
                   s.FullName     AS FullName,
                   i.Name         AS InstitutionName,
                   CASE WHEN a.Id IS NULL THEN 'NotStarted'
                        ELSE CASE a.Status WHEN 0 THEN 'InProgress' WHEN 1 THEN 'Submitted' WHEN 2 THEN 'AutoSubmitted'
                                           WHEN 3 THEN 'Terminated' WHEN 4 THEN 'Scored' WHEN 5 THEN 'Reopened'
                                           ELSE 'Unknown' END END                                      AS AttemptStatus,
                   a.StartedAtUtc   AS StartedAtUtc,
                   a.DeadlineUtc    AS DeadlineUtc,
                   a.SubmittedAtUtc AS SubmittedAtUtc,
                   CASE ISNULL(att.Status, 0) WHEN 1 THEN 'Present' WHEN 2 THEN 'Absent'
                                              WHEN 3 THEN 'Disqualified' ELSE 'NotMarked' END          AS AttendanceStatus
            FROM exam.Examinations e
            JOIN reg.ExamRegistrations reg ON reg.ExaminationId = e.Id AND reg.Status = 1   -- Approved
            JOIN reg.Students s            ON s.Id = reg.StudentId
            JOIN org.Institutions i        ON i.Id = reg.InstitutionId
            OUTER APPLY (
                SELECT TOP 1 aa.PublicId, aa.Status, aa.StartedAtUtc, aa.DeadlineUtc, aa.SubmittedAtUtc, aa.Id
                FROM dlv.Attempts aa
                WHERE aa.RegistrationId = reg.Id
                ORDER BY aa.Id DESC) a
            LEFT JOIN reg.Attendance att ON att.RegistrationId = reg.Id
            WHERE e.PublicId = @examPublicId{filter}
            ORDER BY s.StudentNo
            """, args, cancellationToken: ct));
        return rows.ToList();
    }
}
