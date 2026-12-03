using System.Data;
using Dapper;
using iExam.Infrastructure.Security;
using iExam.Modules.Delivery.Security;
using iExam.SharedKernel.Results;
using Microsoft.Data.SqlClient;

namespace iExam.Modules.Delivery.Application;

public sealed record RealLoginRequest(string ExamCode, string EnrollmentNo, string Cnic, string Password);

/// <summary>
/// The real exam-delivery entry points (Phase 7), replacing the Phase-2 spike's LoadCandidate path. Login is
/// three-factor (examination + enrollment number + CNIC + exam password) verified against the real student,
/// registration and credential rows; start/submit use the real registration/examination-backed procedures.
/// The session token carries the exam-registration id, which <see cref="DeliveryService"/>'s paper/answer
/// endpoints already treat as the attempt owner.
/// </summary>
public sealed class RealDeliveryService(
    DeliveryConnectionFactory connectionFactory,
    ExamSessionTokenService tokens,
    IPiiProtector pii,
    IExamCredentialProtector credentials)
{
    public async Task<Result<LoginResponse>> LoginAsync(RealLoginRequest request, CancellationToken ct)
    {
        await using var conn = await connectionFactory.OpenAsync(ct);

        // Examination must be live for exam login; the start procedure enforces the precise window.
        var examId = await conn.ExecuteScalarAsync<long?>(new CommandDefinition(
            "SELECT Id FROM exam.Examinations WHERE Code = @ExamCode AND Status = 5",
            new { request.ExamCode }, cancellationToken: ct));
        if (examId is null)
        {
            return Error.Unauthorized("auth.invalid_credentials", "Invalid examination, enrollment number, CNIC or password.");
        }

        var student = await conn.QuerySingleOrDefaultAsync<(long Id, byte[] NationalIdHash)>(new CommandDefinition(
            "SELECT Id, NationalIdHash FROM reg.Students WHERE StudentNo = @EnrollmentNo",
            new { request.EnrollmentNo }, cancellationToken: ct));
        if (student.Id == 0 || student.NationalIdHash is null
            || !CryptographicEquals(student.NationalIdHash, pii.Hash(request.Cnic)))
        {
            return Error.Unauthorized("auth.invalid_credentials", "Invalid examination, enrollment number, CNIC or password.");
        }

        var registrationId = await conn.ExecuteScalarAsync<long?>(new CommandDefinition(
            "SELECT Id FROM reg.ExamRegistrations WHERE ExaminationId = @examId AND StudentId = @sid AND Status = 1",
            new { examId, sid = student.Id }, cancellationToken: ct));
        if (registrationId is null)
        {
            return Error.Unauthorized("auth.invalid_credentials", "Invalid examination, enrollment number, CNIC or password.");
        }

        var hmac = await conn.ExecuteScalarAsync<byte[]?>(new CommandDefinition(
            "SELECT SecretHmac FROM reg.ExamCredentials WHERE RegistrationId = @rid AND Status = 0",
            new { rid = registrationId }, cancellationToken: ct));
        if (hmac is null || !credentials.Verify(request.Password, hmac))
        {
            return Error.Unauthorized("auth.invalid_credentials", "Invalid examination, enrollment number, CNIC or password.");
        }

        var expires = DateTimeOffset.UtcNow.AddHours(6);
        return new LoginResponse(tokens.Issue(registrationId.Value, expires), expires);
    }

    public async Task<Result<StartResponse>> StartAsync(long registrationId, CancellationToken ct)
    {
        await using var conn = await connectionFactory.OpenAsync(ct);
        try
        {
            return await conn.QuerySingleAsync<StartResponse>(new CommandDefinition(
                "dlv.usp_StartAttemptReal", new { RegistrationId = registrationId },
                commandType: CommandType.StoredProcedure, cancellationToken: ct));
        }
        catch (SqlException ex) when (ex.Number is >= 50101 and <= 50106)
        {
            return ex.Number switch
            {
                50103 => Error.Conflict("paper.not_ready", "Your examination paper is not ready yet."),
                50104 => Error.Conflict("attendance.required", "You must be marked present before starting."),
                50105 => Error.Conflict("attempt.already_attempted", "You have already attempted this examination."),
                50106 => Error.Conflict("attempt.outside_window", "The examination is not open for starting right now."),
                50102 => Error.Forbidden("registration.not_approved", "Your registration is not approved."),
                _ => Error.NotFound("registration.not_found", "Registration not found.")
            };
        }
    }

    public async Task<Result<SubmitResponse>> SubmitAsync(long registrationId, long attemptId, byte reason, CancellationToken ct)
    {
        await using var conn = await connectionFactory.OpenAsync(ct);
        var owner = await conn.ExecuteScalarAsync<long?>(new CommandDefinition(
            "SELECT RegistrationId FROM dlv.Attempts WHERE Id = @attemptId",
            new { attemptId }, cancellationToken: ct));
        if (owner != registrationId)
        {
            return Error.Forbidden("attempt.not_yours", "This attempt does not belong to you.");
        }

        return await conn.QuerySingleAsync<SubmitResponse>(new CommandDefinition(
            "dlv.usp_SubmitAttemptReal", new { AttemptId = attemptId, Reason = reason },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    private static bool CryptographicEquals(byte[] a, byte[] b)
        => System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(a, b);
}
