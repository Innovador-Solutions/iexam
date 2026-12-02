using iExam.SharedKernel.Domain;

namespace iExam.Modules.Examinations.Domain;

public enum ExamType { Modular = 0, SemesterEnd = 1, Comprehensive = 2 }
public enum PaperMode { Fixed = 0, Pool = 1 }
public enum OrderingMode { FullShuffle = 0, SectionedShuffle = 1, Fixed = 2 }
public enum MultiAnswerPolicy { AllOrNothing = 0, PartialNoWrong = 1, PartialWithPenalty = 2 }

/// <summary>Paper version lifecycle (docs/05 §2).</summary>
public enum PaperVersionStatus
{
    Draft = 0, Submitted = 1, InReview = 2, Returned = 3, Rejected = 4, Approved = 5, Superseded = 6, Revoked = 7
}

/// <summary>An examination paper definition (not a scheduled offering). Versioned; Board master data.</summary>
public sealed class ExamPaper : AggregateRoot, IAuditable, ISoftDeletable
{
    public required string Code { get; set; }
    public required string Title { get; set; }
    public ExamType ExamType { get; set; }
    public long CourseVersionId { get; set; }
    public ICollection<ExamPaperVersion> Versions { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}

/// <summary>A specific, approvable version of a paper: structure, marking policy, subjects and selection rules.</summary>
public sealed class ExamPaperVersion : AggregateRoot, IAuditable
{
    public long ExamPaperId { get; set; }
    public int VersionNo { get; set; }
    public PaperVersionStatus Status { get; set; } = PaperVersionStatus.Draft;
    public PaperMode PaperMode { get; set; } = PaperMode.Pool;

    public int TotalQuestions { get; set; }
    public decimal TotalMarks { get; set; }
    public decimal PassingPercent { get; set; } = 50m;

    /// <summary>For Comprehensive exams: the overall-aggregate pass percentage (doc 11 §7). Falls back to PassingPercent.</summary>
    public decimal? ComprehensivePassPercent { get; set; }

    public int DurationMinutes { get; set; } = 90;
    public MultiAnswerPolicy MultiAnswerPolicy { get; set; } = MultiAnswerPolicy.AllOrNothing;
    public bool NegativeMarking { get; set; }
    public OrderingMode OrderingMode { get; set; } = OrderingMode.FullShuffle;
    public bool ShuffleOptions { get; set; } = true;
    public bool AllowBackNavigation { get; set; } = true;

    public long? SetterUserId { get; set; }
    public long? CheckerUserId { get; set; }

    public ICollection<PaperSemester> Semesters { get; set; } = [];
    public ICollection<PaperSubject> Subjects { get; set; } = [];
    public ICollection<PaperRule> Rules { get; set; } = [];
    public ICollection<PaperApproval> Approvals { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

/// <summary>A semester included in the paper (one for Modular/Semester-End; many for Comprehensive).</summary>
public sealed class PaperSemester
{
    public long PaperVersionId { get; set; }
    public long SemesterId { get; set; }
    public int DisplayOrder { get; set; }
}

/// <summary>An included subject with its weightage. Excluded subjects simply have no row (Setter include/exclude).</summary>
public sealed class PaperSubject
{
    public long PaperVersionId { get; set; }
    public long SubjectId { get; set; }

    /// <summary>Percent of total questions drawn from this subject.</summary>
    public decimal QuestionPercent { get; set; }

    /// <summary>Percent of total marks from this subject (may differ from QuestionPercent — doc 11 §Q-07).</summary>
    public decimal MarksPercent { get; set; }

    /// <summary>Optional per-subject minimum pass % (Semester-End only; never applied to Comprehensive).</summary>
    public decimal? MinPassPercent { get; set; }
    public int DisplayOrder { get; set; }
}

/// <summary>
/// A selection bucket: how many questions of a given subject × difficulty (× optional topic) to include, and
/// the marks each carries. Marks live on the rule (not the bank question) so every candidate's paper totals
/// are identical (doc 03 R-22).
/// </summary>
public sealed class PaperRule : Entity
{
    public long PaperVersionId { get; set; }
    public long SubjectId { get; set; }
    public QuestionBank.Domain.Difficulty Difficulty { get; set; }
    public long? TopicId { get; set; }
    public int QuestionCount { get; set; }
    public decimal MarksPerQuestion { get; set; }
    public decimal NegativeMarksPerQuestion { get; set; }
}

/// <summary>An entry in the paper's approval history (submit/return/reject/approve) with actor + comments.</summary>
public sealed class PaperApproval : Entity
{
    public long PaperVersionId { get; set; }
    public PaperAction Action { get; set; }
    public long? ByUserId { get; set; }
    public string? Comments { get; set; }
    public DateTimeOffset AtUtc { get; set; }
}

public enum PaperAction { Submitted = 0, Returned = 1, Rejected = 2, Approved = 3, Revoked = 4 }
