using System.Data;
using Dapper;
using iExam.Modules.Results.Scoring;
using iExam.SharedKernel.Results;
using Microsoft.Data.SqlClient;

namespace iExam.Modules.Results.Application;

public sealed record ResultView(
    decimal TotalMarks, decimal Obtained, decimal Percent, int Outcome, string? Grade, int ReleaseStatus, bool AlreadyScored);

/// <summary>
/// Scores an attempt into an authoritative <c>res.Result</c> (+ subject results) using the pure
/// <see cref="ScoringEngine"/>, applying the paper's marking policy, per-subject minimums, grade bands and the
/// comprehensive overall-aggregate override. Immediate-release examinations mark the result Released at once;
/// held examinations leave it Pending for the Controller. Result cards + notifications are produced
/// asynchronously by the Worker (docs/06 §6). Uses Dapper so the lean ExamApi can score inline on submit.
/// </summary>
public sealed class ResultService(ResultsConnectionFactory connectionFactory)
{
    public async Task<Result<ResultView>> SubmitAndScoreAsync(long registrationId, long attemptId, byte reason, CancellationToken ct)
    {
        await using var conn = connectionFactory.Create();
        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        var owner = await conn.ExecuteScalarAsync<long?>(new CommandDefinition(
            "SELECT RegistrationId FROM dlv.Attempts WHERE Id = @attemptId", new { attemptId }, tx, cancellationToken: ct));
        if (owner != registrationId)
        {
            return Error.Forbidden("attempt.not_yours", "This attempt does not belong to you.");
        }

        var newStatus = reason == 1 ? (byte)2 : (byte)1;       // Timeout -> AutoSubmitted, else Submitted
        var claimed = await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE dlv.Attempts SET Status=@newStatus, SubmittedAtUtc=SYSUTCDATETIME(), SubmitReason=@reason WHERE Id=@attemptId AND Status=0",
            new { attemptId, newStatus, reason }, tx, cancellationToken: ct));

        if (claimed == 0)
        {
            var existing = await ReadExistingAsync(conn, tx, attemptId, ct);
            await tx.CommitAsync(ct);
            return existing ?? (Result<ResultView>)Error.Conflict("attempt.not_in_progress", "This attempt is no longer in progress.");
        }

        var view = await ScoreInternalAsync(conn, tx, attemptId, reason == 2 ? AttemptDisposition.Disqualified : AttemptDisposition.Scored, ct);
        await tx.CommitAsync(ct);
        return view;
    }

    /// <summary>Scores an already-finalized attempt that has no current result yet (Worker drain for auto-submits).</summary>
    public async Task<Result<ResultView>> ScoreExistingAsync(long attemptId, CancellationToken ct)
    {
        await using var conn = connectionFactory.Create();
        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        var existing = await ReadExistingAsync(conn, tx, attemptId, ct);
        if (existing is not null)
        {
            await tx.CommitAsync(ct);
            return existing.Value;
        }

        var status = await conn.ExecuteScalarAsync<byte?>(new CommandDefinition(
            "SELECT Status FROM dlv.Attempts WHERE Id=@attemptId", new { attemptId }, tx, cancellationToken: ct));
        var disposition = status == 3 ? AttemptDisposition.Disqualified : AttemptDisposition.Scored;
        var view = await ScoreInternalAsync(conn, tx, attemptId, disposition, ct);
        await tx.CommitAsync(ct);
        return view;
    }

    private static async Task<Result<ResultView>?> ReadExistingAsync(SqlConnection conn, SqlTransaction tx, long attemptId, CancellationToken ct)
    {
        var r = await conn.QuerySingleOrDefaultAsync<(decimal TotalMarks, decimal Obtained, decimal Percent, int Outcome, string? Grade, int ReleaseStatus)?>(
            new CommandDefinition(
                "SELECT TotalMarks, Obtained, [Percent], Outcome, Grade, ReleaseStatus FROM res.Results WHERE AttemptId=@attemptId AND IsCurrent=1",
                new { attemptId }, tx, cancellationToken: ct));
        if (r is null)
        {
            return null;
        }

        var v = r.Value;
        return new ResultView(v.TotalMarks, v.Obtained, v.Percent, v.Outcome, v.Grade, v.ReleaseStatus, AlreadyScored: true);
    }

    private static async Task<ResultView> ScoreInternalAsync(
        SqlConnection conn, SqlTransaction tx, long attemptId, AttemptDisposition disposition, CancellationToken ct)
    {
        var meta = await conn.QuerySingleAsync<ScoreMeta>(new CommandDefinition("""
            SELECT a.CandidatePaperId AS PaperId, pv.Id AS PaperVersionId, pv.MultiAnswerPolicy, pv.NegativeMarking,
                   pv.PassingPercent, ISNULL(pv.ComprehensivePassPercent, pv.PassingPercent) AS ComprehensivePassPercent,
                   e.Kind AS ExamKind, e.ResultReleasePolicy, a.RegistrationId AS RegistrationId, r.ExaminationId, r.StudentId, r.InstitutionId
            FROM dlv.Attempts a
            JOIN reg.ExamRegistrations r ON r.Id = a.RegistrationId
            JOIN exam.Examinations e ON e.Id = r.ExaminationId
            JOIN exam.ExamPaperVersions pv ON pv.Id = e.PaperVersionId
            WHERE a.Id = @attemptId
            """, new { attemptId }, tx, cancellationToken: ct));

        var items = (await conn.QueryAsync<ItemRow>(new CommandDefinition("""
            SELECT i.SubjectId, i.Type, i.Marks, i.NegativeMarks, i.CorrectMask, ISNULL(ca.SelectedMask, 0) AS SelectedMask
            FROM dlv.CandidatePaperItems i
            LEFT JOIN dlv.CandidateAnswers ca ON ca.AttemptId = @attemptId AND ca.SlotNo = i.SlotNo
            WHERE i.CandidatePaperId = @paperId
            """, new { attemptId, paperId = meta.PaperId }, tx, cancellationToken: ct))).ToList();

        var subjectMins = (await conn.QueryAsync<(long SubjectId, decimal MinPassPercent)>(new CommandDefinition(
            "SELECT SubjectId, MinPassPercent FROM exam.PaperSubjects WHERE PaperVersionId=@pvId AND MinPassPercent IS NOT NULL",
            new { pvId = meta.PaperVersionId }, tx, cancellationToken: ct))).ToDictionary(x => x.SubjectId, x => x.MinPassPercent);

        var bands = (await conn.QueryAsync<(string Code, string Label, decimal MinPercent)>(new CommandDefinition(
            "SELECT b.Code, b.Label, b.MinPercent FROM res.GradeBands b JOIN res.GradeSchemes s ON s.Id=b.GradeSchemeId WHERE s.IsDefault=1",
            transaction: tx, cancellationToken: ct)))
            .Select(x => new GradeBandSpec(x.Code, x.Label, x.MinPercent)).ToList();

        var policy = new ScoringPolicy
        {
            MultiAnswerPolicy = (MultiAnswerPolicy)meta.MultiAnswerPolicy,
            NegativeMarking = meta.NegativeMarking,
            PassingPercent = meta.PassingPercent,
            IsComprehensive = meta.ExamKind == 2,
            ComprehensivePassPercent = meta.ComprehensivePassPercent,
            SubjectMinPassPercent = subjectMins,
            GradeBands = bands
        };

        var scored = ScoringEngine.Score(
            items.Select(i => new ScoredItem(i.SubjectId, i.Type, i.Marks, i.NegativeMarks, i.CorrectMask, i.SelectedMask)).ToList(),
            policy, disposition);

        var releaseStatus = meta.ResultReleasePolicy == 0 ? 1 : 0;    // Immediate -> Released, else Pending
        var resultId = await conn.ExecuteScalarAsync<long>(new CommandDefinition("""
            INSERT res.Results (PublicId, AttemptId, RegistrationId, ExaminationId, StudentId, InstitutionId,
                                TotalMarks, Obtained, [Percent], Outcome, Grade, ReleaseStatus, Revision, IsCurrent,
                                ScoredAtUtc, ReleasedAtUtc, CreatedAtUtc)
            OUTPUT inserted.Id
            VALUES (NEWID(), @AttemptId, @RegistrationId, @ExaminationId, @StudentId, @InstitutionId,
                    @TotalMarks, @Obtained, @Percent, @Outcome, @Grade, @ReleaseStatus, 1, 1,
                    SYSUTCDATETIME(), CASE WHEN @ReleaseStatus=1 THEN SYSUTCDATETIME() ELSE NULL END, SYSUTCDATETIME())
            """, new
        {
            AttemptId = attemptId,
            meta.RegistrationId,
            meta.ExaminationId,
            meta.StudentId,
            meta.InstitutionId,
            scored.TotalMarks,
            scored.Obtained,
            Percent = scored.Percent,
            Outcome = (int)scored.Outcome,
            scored.Grade,
            ReleaseStatus = releaseStatus
        }, tx, cancellationToken: ct));

        foreach (var s in scored.Subjects)
        {
            await conn.ExecuteAsync(new CommandDefinition(
                "INSERT res.SubjectResults (PublicId, ResultId, SubjectId, Max, Obtained, [Percent], Passed) VALUES (NEWID(),@ResultId,@SubjectId,@Max,@Obtained,@Percent,@Passed)",
                new { ResultId = resultId, s.SubjectId, s.Max, s.Obtained, Percent = s.Percent, s.Passed }, tx, cancellationToken: ct));
        }

        await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE dlv.Attempts SET Status=4 WHERE Id=@attemptId", new { attemptId }, tx, cancellationToken: ct));

        // Outbox event for async card generation + notifications.
        await conn.ExecuteAsync(new CommandDefinition(
            "INSERT cfg.OutboxMessages (MessageId, Type, Payload, OccurredAtUtc, Attempts) VALUES (NEWID(), 'result.calculated', @payload, SYSUTCDATETIME(), 0)",
            new { payload = $"{{\"resultId\":{resultId}}}" }, tx, cancellationToken: ct));

        return new ResultView(scored.TotalMarks, scored.Obtained, scored.Percent, (int)scored.Outcome, scored.Grade, releaseStatus, AlreadyScored: false);
    }

    private sealed class ScoreMeta
    {
        public long PaperId { get; set; }
        public long PaperVersionId { get; set; }
        public int MultiAnswerPolicy { get; set; }
        public bool NegativeMarking { get; set; }
        public decimal PassingPercent { get; set; }
        public decimal ComprehensivePassPercent { get; set; }
        public int ExamKind { get; set; }
        public int ResultReleasePolicy { get; set; }
        public long RegistrationId { get; set; }
        public long ExaminationId { get; set; }
        public long StudentId { get; set; }
        public long InstitutionId { get; set; }
    }

    private sealed class ItemRow
    {
        public long SubjectId { get; set; }
        public int Type { get; set; }
        public decimal Marks { get; set; }
        public decimal NegativeMarks { get; set; }
        public int CorrectMask { get; set; }
        public int SelectedMask { get; set; }
    }
}
