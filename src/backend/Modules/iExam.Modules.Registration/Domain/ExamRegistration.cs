using iExam.SharedKernel.Domain;

namespace iExam.Modules.Registration.Domain;

/// <summary>Lifecycle of a candidate's registration for a specific examination (docs/05 §4.1).</summary>
public enum ExamRegistrationStatus
{
    Submitted = 0, Approved = 1, Rejected = 2, Cancelled = 3, Withdrawn = 4
}

/// <summary>
/// A candidate's registration for an examination (distinct from course enrollment). Created only after the
/// eligibility engine passes; bound to the active course enrollment and to the immutable eligibility snapshot
/// that authorized it, so the decision cannot be re-litigated later.
/// </summary>
public sealed class ExamRegistration : AggregateRoot, IAuditable, ICampusOwned
{
    public long ExaminationId { get; set; }
    public long StudentId { get; set; }
    public long CourseEnrollmentId { get; set; }
    public long EligibilityEvaluationId { get; set; }
    public long InstitutionId { get; set; }
    public long CampusId { get; set; }
    public int AttemptNo { get; set; } = 1;
    public long? SittingId { get; set; }
    public ExamRegistrationStatus Status { get; set; } = ExamRegistrationStatus.Submitted;
    public long? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? RejectionReason { get; set; }

    long ICampusOwned.CampusId => CampusId;

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}
