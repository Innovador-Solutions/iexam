using System.Text.Json;
using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Registration.Domain;
using iExam.Modules.Registration.Eligibility;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Registration.Application;

/// <summary>Examination-scope facts the caller (which can read the Examinations module) supplies to the gate.</summary>
public sealed record ExaminationGateContext
{
    public required long ExaminationId { get; init; }
    public required bool IsRegistrationOpen { get; init; }
    public required DateOnly RegistrationDate { get; init; }
    public bool DurationRuleApplies { get; init; }
    public decimal MinMonths { get; init; } = 35.7m;
    public string ConventionVersion { get; init; } = MonthDurationConvention.Default;
    public IReadOnlyCollection<int> RequiredPriorSemesters { get; init; } = [];
    public IReadOnlySet<int> PassedSemesters { get; init; } = new HashSet<int>();
    public int MaxAttempts { get; init; } = 1;
}

public sealed record ExamRegistrationOutcome(bool Eligible, Guid? RegistrationPublicId, EligibilityResult Eligibility);

/// <summary>
/// Registers a candidate for an examination, gated by the eligibility engine. The eligibility decision is
/// always snapshotted (for audit); a registration row is created only when the candidate is eligible.
/// </summary>
public sealed class ExamRegistrationService(AppDbContext db, IClock clock, IAuditWriter audit, EligibilityService eligibility)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<ExamRegistrationOutcome>> RegisterAsync(
        Guid studentPublicId, ExaminationGateContext ctx, CancellationToken ct = default)
    {
        if (!ctx.IsRegistrationOpen)
        {
            return Error.Conflict("examination.registration_closed", "Registration is not open for this examination.");
        }

        var student = await db.Set<Student>().FirstOrDefaultAsync(s => s.PublicId == studentPublicId, ct);
        if (student is null)
        {
            return Error.NotFound("student.not_found", "Student not found.");
        }

        var enrollment = await db.Set<CourseEnrollment>()
            .Where(e => e.StudentId == student.Id && (e.Status == EnrollmentStatus.Approved || e.Status == EnrollmentStatus.Active))
            .OrderByDescending(e => e.Id)
            .FirstOrDefaultAsync(ct);
        if (enrollment is null)
        {
            return Error.Conflict("enrollment.not_active", "The student has no active course enrollment.");
        }

        var existing = await db.Set<ExamRegistration>()
            .Where(r => r.ExaminationId == ctx.ExaminationId && r.StudentId == student.Id
                && (r.Status == ExamRegistrationStatus.Submitted || r.Status == ExamRegistrationStatus.Approved))
            .CountAsync(ct);
        if (existing >= ctx.MaxAttempts)
        {
            return Error.Conflict("examination.max_attempts", "The maximum number of registrations for this examination has been reached.");
        }

        // Evaluate + snapshot eligibility (always persisted).
        var evalResult = await eligibility.EvaluateAndSnapshotAsync(new EvaluateEligibilityRequest
        {
            ExaminationId = ctx.ExaminationId,
            StudentId = student.Id,
            RegistrationDate = ctx.RegistrationDate,
            DurationRuleApplies = ctx.DurationRuleApplies,
            MinMonths = ctx.MinMonths,
            ConventionVersion = ctx.ConventionVersion,
            RequiredPriorSemesters = ctx.RequiredPriorSemesters,
            PassedSemesters = ctx.PassedSemesters
        }, ct);
        if (evalResult.IsFailure)
        {
            return evalResult.Error;
        }

        var eligibilityResult = evalResult.Value;
        var snapshot = await db.Set<EligibilityEvaluation>()
            .Where(e => e.ExaminationId == ctx.ExaminationId && e.StudentId == student.Id)
            .OrderByDescending(e => e.Id).FirstAsync(ct);

        if (!eligibilityResult.Eligible)
        {
            return new ExamRegistrationOutcome(false, null, eligibilityResult);
        }

        var registration = new ExamRegistration
        {
            ExaminationId = ctx.ExaminationId,
            StudentId = student.Id,
            CourseEnrollmentId = enrollment.Id,
            EligibilityEvaluationId = snapshot.Id,
            InstitutionId = student.InstitutionId,
            CampusId = student.CampusId,
            AttemptNo = existing + 1,
            Status = ExamRegistrationStatus.Submitted
        };
        db.Add(registration);
        audit.Write("exam_registration.submitted", nameof(ExamRegistration), registration.PublicId.ToString(),
            after: new { ctx.ExaminationId, student.StudentNo });
        await db.SaveChangesAsync(ct);

        return new ExamRegistrationOutcome(true, registration.PublicId, eligibilityResult);
    }

    public async Task<Result> ApproveAsync(Guid registrationPublicId, long actorId, CancellationToken ct = default)
    {
        var reg = await db.Set<ExamRegistration>().FirstOrDefaultAsync(r => r.PublicId == registrationPublicId, ct);
        if (reg is null)
        {
            return Error.NotFound("exam_registration.not_found", "Registration not found.");
        }

        if (reg.Status != ExamRegistrationStatus.Submitted)
        {
            return Error.Conflict("exam_registration.invalid_state", $"Only a Submitted registration can be approved (currently {reg.Status}).");
        }

        reg.Status = ExamRegistrationStatus.Approved;
        reg.ApprovedBy = actorId;
        reg.ApprovedAtUtc = clock.UtcNow;
        audit.Write("exam_registration.approved", nameof(ExamRegistration), reg.PublicId.ToString());
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> RejectAsync(Guid registrationPublicId, string reason, CancellationToken ct = default)
    {
        var reg = await db.Set<ExamRegistration>().FirstOrDefaultAsync(r => r.PublicId == registrationPublicId, ct);
        if (reg is null)
        {
            return Error.NotFound("exam_registration.not_found", "Registration not found.");
        }

        if (reg.Status != ExamRegistrationStatus.Submitted)
        {
            return Error.Conflict("exam_registration.invalid_state", $"Only a Submitted registration can be rejected (currently {reg.Status}).");
        }

        reg.Status = ExamRegistrationStatus.Rejected;
        reg.RejectionReason = reason;
        audit.Write("exam_registration.rejected", nameof(ExamRegistration), reg.PublicId.ToString(), reason: reason);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
