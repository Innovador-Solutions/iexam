using System.Text.Json;
using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Registration.Domain;
using iExam.Modules.Registration.Eligibility;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Registration.Application;

public sealed record EvaluateEligibilityRequest
{
    public required long ExaminationId { get; init; }
    public required long StudentId { get; init; }
    public required DateOnly RegistrationDate { get; init; }
    public bool DurationRuleApplies { get; init; }
    public decimal MinMonths { get; init; } = 35.7m;
    public string ConventionVersion { get; init; } = MonthDurationConvention.Default;
    public IReadOnlyCollection<int> RequiredPriorSemesters { get; init; } = [];
    public IReadOnlySet<int> PassedSemesters { get; init; } = new HashSet<int>();
}

/// <summary>
/// Evaluates a student's eligibility for an examination and persists an <see cref="EligibilityEvaluation"/>
/// snapshot. The snapshot pins the registration date and matric date used, so the decision is immutable even
/// if examination dates change later.
/// </summary>
public sealed class EligibilityService(AppDbContext db, IClock clock, IAuditWriter audit)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<EligibilityResult>> EvaluateAndSnapshotAsync(
        EvaluateEligibilityRequest request, CancellationToken ct = default)
    {
        var student = await db.Set<Student>().AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.StudentId, ct);
        if (student is null)
        {
            return Error.NotFound("student.not_found", "Student not found.");
        }

        var master = await db.Set<AcademicMasterRecord>().AsNoTracking()
            .FirstOrDefaultAsync(a => a.StudentId == request.StudentId, ct);

        var enrollment = await db.Set<CourseEnrollment>().AsNoTracking()
            .Where(e => e.StudentId == request.StudentId
                && (e.Status == EnrollmentStatus.Approved || e.Status == EnrollmentStatus.Active))
            .OrderByDescending(e => e.Id)
            .FirstOrDefaultAsync(ct);

        // Prior-pass rule: derive the semesters the student has already passed from released results
        // when the caller didn't supply an explicit set. A pass = current, Pass outcome, Released. Each
        // examination maps to one or more semester numbers via exam.ExaminationSemesters.
        var passedSemesters = request.PassedSemesters;
        if (passedSemesters.Count == 0 && request.RequiredPriorSemesters.Count > 0)
        {
            var passed = await db.Database.SqlQuery<int>($"""
                SELECT DISTINCT es.SemesterNumber AS Value
                FROM res.Results r
                JOIN exam.ExaminationSemesters es ON es.ExaminationId = r.ExaminationId
                WHERE r.StudentId = {request.StudentId}
                  AND r.IsCurrent = 1 AND r.Outcome = 0 AND r.ReleaseStatus = 1
                """).ToListAsync(ct);
            passedSemesters = passed.ToHashSet();
        }

        var input = new EligibilityInput
        {
            RegistrationDate = request.RegistrationDate,
            MatricExamDate = master?.MatricExamDate,
            MatricVerified = master?.VerificationStatus == VerificationStatus.Verified,
            DurationRuleApplies = request.DurationRuleApplies,
            MinMonths = request.MinMonths,
            ConventionVersion = request.ConventionVersion,
            RequiredPriorSemesters = request.RequiredPriorSemesters,
            PassedSemesters = passedSemesters
        };

        var result = EligibilityEvaluator.Evaluate(input);

        var snapshot = new EligibilityEvaluation
        {
            ExaminationId = request.ExaminationId,
            StudentId = request.StudentId,
            EnrollmentId = enrollment?.Id ?? 0,
            InstitutionId = student.InstitutionId,
            EvaluatedAtUtc = clock.UtcNow,
            RegistrationDateUsed = request.RegistrationDate,
            MatricExamDateUsed = master?.MatricExamDate,
            MinMonthsRule = request.MinMonths,
            ConventionVersion = request.ConventionVersion,
            EarliestPermittedDate = result.EarliestPermittedDate,
            MatricVerifiedAtEval = input.MatricVerified,
            DurationRulePassed = result.DurationRulePassed,
            PriorPassRulePassed = result.PriorPassRulePassed,
            Eligible = result.Eligible,
            ReasonsJson = JsonSerializer.Serialize(result.Reasons, Json)
        };
        db.Add(snapshot);
        audit.Write("eligibility.evaluated", nameof(EligibilityEvaluation), snapshot.PublicId.ToString(),
            after: new { request.ExaminationId, request.StudentId, result.Eligible });
        await db.SaveChangesAsync(ct);

        return result;
    }
}
