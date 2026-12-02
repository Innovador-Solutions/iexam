using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Execution;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Registration.Domain;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Registration.Application;

public sealed class CandidateIdentity
{
    public string StudentNo { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string InstitutionName { get; set; } = "";
    public string ExaminationTitle { get; set; } = "";
}

public sealed record ScanResult(bool Present, bool AlreadyPresent, Guid RegistrationPublicId, CandidateIdentity Candidate);

/// <summary>
/// Exam-centre attendance: verify an admit-card QR and mark the candidate PRESENT (idempotent — the
/// attendance PK is the registration, so a second scan cannot create a duplicate), plus a controlled manual
/// override with a mandatory reason (docs §18).
/// </summary>
public sealed class AttendanceService(AppDbContext db, IClock clock, IAuditWriter audit, IExecutionContext execution, QrTokenService qr)
{
    public async Task<Result<ScanResult>> ScanAsync(string token, long examVenueId, string? deviceId, CancellationToken ct = default)
    {
        var registrationId = qr.TryResolve(token);
        if (registrationId is null)
        {
            return Error.Validation("attendance.invalid_qr", "The QR code is invalid or has been tampered with.");
        }

        var hash = QrTokenService.HashOf(token);
        var qrToken = await db.Set<QrToken>().FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (qrToken is null || qrToken.Status != QrTokenStatus.Active)
        {
            return Error.Conflict("attendance.qr_not_active", "This admit card QR is not valid for attendance.");
        }

        var reg = await db.Set<ExamRegistration>().FirstOrDefaultAsync(r => r.Id == registrationId.Value, ct);
        if (reg is null)
        {
            return Error.NotFound("exam_registration.not_found", "Registration not found.");
        }

        if (reg.Status != ExamRegistrationStatus.Approved)
        {
            return Error.Conflict("exam_registration.not_approved", "This candidate's registration is not approved.");
        }

        var candidate = await LoadCandidateAsync(reg.Id, ct);

        var attendance = await db.Set<Attendance>().FirstOrDefaultAsync(a => a.RegistrationId == reg.Id, ct);
        if (attendance is { Status: AttendanceStatus.Present })
        {
            return new ScanResult(true, AlreadyPresent: true, reg.PublicId, candidate);
        }

        if (attendance is null)
        {
            attendance = new Attendance { RegistrationId = reg.Id };
            db.Add(attendance);
        }

        attendance.ExamVenueId = examVenueId;
        attendance.Status = AttendanceStatus.Present;
        attendance.MarkedAtUtc = clock.UtcNow;
        attendance.MarkedBy = execution.ActorId;
        attendance.Method = AttendanceMethod.Qr;
        attendance.DeviceId = deviceId;

        db.Add(new AttendanceEvent
        {
            RegistrationId = reg.Id, Status = AttendanceStatus.Present, Method = AttendanceMethod.Qr,
            ByUserId = execution.ActorId, AtUtc = clock.UtcNow, Note = "QR scan"
        });
        audit.Write("attendance.present", nameof(Attendance), reg.PublicId.ToString(), after: new { examVenueId, method = "QR" });
        await db.SaveChangesAsync(ct);

        return new ScanResult(true, AlreadyPresent: false, reg.PublicId, candidate);
    }

    public async Task<Result> ManualOverrideAsync(
        Guid registrationPublicId, AttendanceStatus status, long examVenueId, string reason, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Error.Validation("attendance.reason_required", "A reason is required for a manual attendance override.");
        }

        var reg = await db.Set<ExamRegistration>().FirstOrDefaultAsync(r => r.PublicId == registrationPublicId, ct);
        if (reg is null)
        {
            return Error.NotFound("exam_registration.not_found", "Registration not found.");
        }

        var attendance = await db.Set<Attendance>().FirstOrDefaultAsync(a => a.RegistrationId == reg.Id, ct);
        if (attendance is null)
        {
            attendance = new Attendance { RegistrationId = reg.Id };
            db.Add(attendance);
        }

        attendance.ExamVenueId = examVenueId;
        attendance.Status = status;
        attendance.MarkedAtUtc = clock.UtcNow;
        attendance.MarkedBy = execution.ActorId;
        attendance.Method = AttendanceMethod.Manual;
        attendance.Reason = reason;

        db.Add(new AttendanceEvent
        {
            RegistrationId = reg.Id, Status = status, Method = AttendanceMethod.Manual,
            ByUserId = execution.ActorId, AtUtc = clock.UtcNow, Note = reason
        });
        audit.Write("attendance.manual_override", nameof(Attendance), reg.PublicId.ToString(), after: new { status }, reason: reason);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<CandidateIdentity> LoadCandidateAsync(long registrationId, CancellationToken ct)
        => await db.Database.SqlQuery<CandidateIdentity>($"""
            SELECT s.StudentNo AS StudentNo, s.FullName AS StudentName,
                   i.Name AS InstitutionName, e.Title AS ExaminationTitle
            FROM reg.ExamRegistrations r
            JOIN reg.Students s ON s.Id = r.StudentId
            JOIN org.Institutions i ON i.Id = r.InstitutionId
            JOIN exam.Examinations e ON e.Id = r.ExaminationId
            WHERE r.Id = {registrationId}
            """).FirstAsync(ct);
}
