using System.Data;
using Dapper;
using iExam.Modules.Delivery.Security;
using iExam.SharedKernel.Results;
using Microsoft.Data.SqlClient;

namespace iExam.Modules.Delivery.Application;

/// <summary>
/// The exam-delivery hot path. Uses Dapper + stored procedures directly (no EF change tracking) so the
/// 10k-candidate path stays a single short round-trip per operation. This is the service the load test drives.
/// </summary>
public sealed class DeliveryService(
    DeliveryConnectionFactory connectionFactory,
    ExamPasswordHasher passwordHasher,
    ExamSessionTokenService tokens)
{
    public async Task<Result<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        await using var conn = await connectionFactory.OpenAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<(long Id, byte[] PasswordHmac, byte[] Cnic)>(
            new CommandDefinition(
                "SELECT Id, PasswordHmac, Cnic FROM dlv.LoadCandidates WHERE EnrollmentNo = @EnrollmentNo",
                new { request.EnrollmentNo }, cancellationToken: ct));

        if (row.Id == 0 || !passwordHasher.Verify(request.Password, row.PasswordHmac))
        {
            // Same error whether the enrollment number or the password is wrong (no account enumeration).
            return Error.Unauthorized("auth.invalid_credentials", "Invalid enrollment number, CNIC or password.");
        }

        var expires = DateTimeOffset.UtcNow.AddHours(6);
        var token = tokens.Issue(row.Id, expires);
        return new LoginResponse(token, expires);
    }

    public async Task<Result<StartResponse>> StartAsync(long candidateId, CancellationToken ct)
    {
        await using var conn = await connectionFactory.OpenAsync(ct);
        try
        {
            var row = await conn.QuerySingleAsync<StartResponse>(new CommandDefinition(
                "dlv.usp_StartAttempt",
                new { CandidateId = candidateId },
                commandType: CommandType.StoredProcedure, cancellationToken: ct));
            return row;
        }
        catch (SqlException ex) when (ex.Number >= 50001 && ex.Number <= 50004)
        {
            return MapStartError(ex);
        }
    }

    public async Task<Result<PaperResponse>> GetPaperAsync(long candidateId, long attemptId, CancellationToken ct)
    {
        await using var conn = await connectionFactory.OpenAsync(ct);

        var attempt = await conn.QuerySingleOrDefaultAsync<(long RegistrationId, byte Status, DateTimeOffset Deadline)>(
            new CommandDefinition(
                "SELECT RegistrationId, Status, DeadlineUtc FROM dlv.Attempts WHERE Id = @attemptId",
                new { attemptId }, cancellationToken: ct));
        if (attempt.RegistrationId != candidateId)
        {
            return Error.Forbidden("attempt.not_yours", "This attempt does not belong to you.");
        }

        // Items + stem (no correctness data is selected — CorrectMask / IsCorrect are never read into a DTO).
        var itemRows = (await conn.QueryAsync<PaperItemRow>(new CommandDefinition(
            """
            SELECT i.SlotNo, i.Type, i.OptionCount, i.OptionOrder, i.SubjectId, i.SnapshotQuestionId, sq.Text AS Stem
            FROM dlv.CandidatePaperItems i
            JOIN dlv.Attempts a ON a.CandidatePaperId = i.CandidatePaperId
            JOIN exam.SnapshotQuestions sq ON sq.Id = i.SnapshotQuestionId
            WHERE a.Id = @attemptId
            ORDER BY i.SlotNo
            """, new { attemptId }, cancellationToken: ct))).ToList();

        // Option texts (canonical index + text only — IsCorrect is deliberately not selected).
        var optionRows = (await conn.QueryAsync<OptionRow>(new CommandDefinition(
            """
            SELECT i.SnapshotQuestionId, so.CanonicalIndex, so.Text
            FROM dlv.CandidatePaperItems i
            JOIN dlv.Attempts a ON a.CandidatePaperId = i.CandidatePaperId
            JOIN exam.SnapshotOptions so ON so.SnapshotQuestionId = i.SnapshotQuestionId
            WHERE a.Id = @attemptId
            """, new { attemptId }, cancellationToken: ct))).ToList();

        var optionsByQuestion = optionRows
            .GroupBy(o => o.SnapshotQuestionId)
            .ToDictionary(g => g.Key, g => g.OrderBy(o => o.CanonicalIndex)
                .Select(o => new PaperOption(o.CanonicalIndex, o.Text)).ToList());

        var items = itemRows.Select(r => new PaperItem(
            r.SlotNo, r.Type, r.OptionCount, r.OptionOrder, r.SubjectId, r.Stem,
            optionsByQuestion.GetValueOrDefault(r.SnapshotQuestionId, []))).ToList();

        var answers = (await conn.QueryAsync<SavedAnswer>(new CommandDefinition(
            "SELECT SlotNo, SelectedMask, MarkedForReview, ClientSeq FROM dlv.CandidateAnswers WHERE AttemptId = @attemptId",
            new { attemptId }, cancellationToken: ct))).ToList();

        return new PaperResponse(attemptId, attempt.Deadline, DateTimeOffset.UtcNow, items, answers);
    }

    public async Task<Result<SaveResponse>> SaveAnswersAsync(
        long candidateId, long attemptId, IReadOnlyList<AnswerEntry> entries, int graceSeconds, CancellationToken ct)
    {
        if (entries.Count == 0)
        {
            return new SaveResponse(0, DateTimeOffset.UtcNow);
        }

        await using var conn = await connectionFactory.OpenAsync(ct);

        var owner = await conn.ExecuteScalarAsync<long?>(new CommandDefinition(
            "SELECT RegistrationId FROM dlv.Attempts WHERE Id = @attemptId",
            new { attemptId }, cancellationToken: ct));
        if (owner != candidateId)
        {
            return Error.Forbidden("attempt.not_yours", "This attempt does not belong to you.");
        }

        var table = new DataTable();
        table.Columns.Add("SlotNo", typeof(short));
        table.Columns.Add("SelectedMask", typeof(int));
        table.Columns.Add("MarkedForReview", typeof(bool));
        table.Columns.Add("ClientSeq", typeof(int));
        foreach (var e in entries)
        {
            table.Rows.Add(e.SlotNo, e.SelectedMask, e.MarkedForReview, e.ClientSeq);
        }

        try
        {
            var result = await conn.QuerySingleAsync<SaveResponse>(new CommandDefinition(
                "dlv.usp_SaveAnswers",
                new
                {
                    AttemptId = attemptId,
                    GraceSeconds = graceSeconds,
                    Entries = table.AsTableValuedParameter("dlv.AnswerBatch")
                },
                commandType: CommandType.StoredProcedure, cancellationToken: ct));
            return result;
        }
        catch (SqlException ex) when (ex.Number is 50010 or 50011 or 50012)
        {
            return ex.Number switch
            {
                50012 => Error.Conflict("attempt.deadline_passed", "The examination time has ended."),
                50011 => Error.Conflict("attempt.not_in_progress", "This attempt is no longer in progress."),
                _ => Error.NotFound("attempt.not_found", "Attempt not found.")
            };
        }
    }

    public async Task<Result<SubmitResponse>> SubmitAsync(
        long candidateId, long attemptId, byte reason, CancellationToken ct)
    {
        await using var conn = await connectionFactory.OpenAsync(ct);
        var owner = await conn.ExecuteScalarAsync<long?>(new CommandDefinition(
            "SELECT RegistrationId FROM dlv.Attempts WHERE Id = @attemptId",
            new { attemptId }, cancellationToken: ct));
        if (owner != candidateId)
        {
            return Error.Forbidden("attempt.not_yours", "This attempt does not belong to you.");
        }

        var result = await conn.QuerySingleAsync<SubmitResponse>(new CommandDefinition(
            "dlv.usp_SubmitAttempt",
            new { AttemptId = attemptId, Reason = reason },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));
        return result;
    }

    private static Error MapStartError(SqlException ex) => ex.Number switch
    {
        50001 => Error.NotFound("candidate.not_found", "Candidate not found."),
        50002 => Error.Conflict("paper.not_ready", "Your examination paper is not ready yet."),
        50003 => Error.Conflict("attempt.already_attempted", "You have already attempted this examination."),
        50004 => Error.Conflict("attempt.outside_window", "The examination is not open for starting right now."),
        _ => Error.Failure("attempt.start_failed", "Could not start the attempt.")
    };

    // Internal projection rows for paper assembly (never exposed; CorrectMask / IsCorrect are never selected).
    private sealed record PaperItemRow(
        short SlotNo, Domain.QuestionType Type, byte OptionCount, string OptionOrder, long SubjectId,
        long SnapshotQuestionId, string Stem);

    private sealed record OptionRow(long SnapshotQuestionId, byte CanonicalIndex, string Text);
}
