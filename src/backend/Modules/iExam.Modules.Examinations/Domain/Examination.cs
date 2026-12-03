using iExam.SharedKernel.Domain;

namespace iExam.Modules.Examinations.Domain;

/// <summary>Scheduling lifecycle of an examination offering (docs/05 §3).</summary>
public enum ExaminationStatus
{
    Draft = 0, Scheduled = 1, RegistrationOpen = 2, RegistrationClosed = 3,
    Locked = 4, Live = 5, Suspended = 6, Closed = 7, ResultsPublished = 8, Cancelled = 9, Archived = 10
}

public enum ResultReleasePolicy { Immediate = 0, HeldUntilReleased = 1 }

/// <summary>
/// A scheduled examination offering delivering an approved paper version. Carries the registration/exam
/// windows, eligibility scope (included semesters), release policy and the final-year duration-rule config.
/// </summary>
public sealed class Examination : AggregateRoot, IAuditable
{
    public required string Code { get; set; }
    public required string Title { get; set; }
    public long PaperVersionId { get; set; }
    public ExamType Kind { get; set; }
    public ExaminationStatus Status { get; set; } = ExaminationStatus.Draft;

    public DateTimeOffset RegistrationOpensUtc { get; set; }
    public DateTimeOffset RegistrationClosesUtc { get; set; }
    public DateTimeOffset WindowOpensUtc { get; set; }
    public DateTimeOffset LastStartUtc { get; set; }
    public DateTimeOffset WindowClosesUtc { get; set; }

    public bool RequireAttendance { get; set; } = true;
    public ResultReleasePolicy ResultReleasePolicy { get; set; } = ResultReleasePolicy.Immediate;
    public int MaxAttempts { get; set; } = 1;

    // Final-year eligibility rule configuration (doc 11 §4–§5).
    public bool DurationRuleApplies { get; set; }
    public decimal MinMonthsRule { get; set; } = 35.7m;
    public string ConventionVersion { get; set; } = "v1";

    public ICollection<ExaminationSemester> Semesters { get; set; } = [];
    public ICollection<Sitting> Sittings { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

/// <summary>A semester an examination covers (its candidates' current semester, and prior-pass prerequisites).</summary>
public sealed class ExaminationSemester
{
    public long ExaminationId { get; set; }
    public long SemesterId { get; set; }

    /// <summary>The semester's ordinal number in its course (used for the prior-pass eligibility check).</summary>
    public int SemesterNumber { get; set; }
}

/// <summary>
/// A venue's exam time inside the examination window. Times are set by the Exam Controller/Assistant
/// (not globally), constrained to the examination window (doc 03 §4 / docs/00 Q-01).
/// </summary>
public sealed class Sitting : AggregateRoot, IAuditable
{
    public long ExaminationId { get; set; }
    public long ExamVenueId { get; set; }
    public DateTimeOffset StartsUtc { get; set; }
    public DateTimeOffset LastStartUtc { get; set; }
    public int? Capacity { get; set; }
    public long? SetByUserId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}
