using iExam.SharedKernel.Domain;

namespace iExam.Modules.Registration.Domain;

/// <summary>
/// Immutable record of an eligibility decision for a (student, examination). The registration date and matric
/// date actually used are pinned here, so later changes to examination dates can never retrospectively alter
/// the decision (client requirement). Never updated after creation.
/// </summary>
public sealed class EligibilityEvaluation : Entity, IAuditable
{
    /// <summary>The examination this decision was made for. Plain id (exam module arrives in Phase 5).</summary>
    public long ExaminationId { get; set; }
    public long StudentId { get; set; }
    public long EnrollmentId { get; set; }
    public long InstitutionId { get; set; }

    public DateTimeOffset EvaluatedAtUtc { get; set; }

    // Pinned inputs — the decision is reproducible from these forever.
    public DateOnly RegistrationDateUsed { get; set; }
    public DateOnly? MatricExamDateUsed { get; set; }
    public decimal MinMonthsRule { get; set; }
    public required string ConventionVersion { get; set; }
    public DateOnly? EarliestPermittedDate { get; set; }

    public bool MatricVerifiedAtEval { get; set; }
    public bool DurationRulePassed { get; set; }
    public bool PriorPassRulePassed { get; set; }
    public bool Eligible { get; set; }
    public required string ReasonsJson { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    long? IAuditable.CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}
