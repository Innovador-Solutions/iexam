using iExam.SharedKernel.Domain;

namespace iExam.Modules.Academic.Domain;

/// <summary>A subject in the catalogue. Reusable across semesters via <see cref="SemesterSubject"/>.</summary>
public sealed class Subject : AggregateRoot, IAuditable, ISoftDeletable
{
    public required string Code { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public decimal MaxMarks { get; set; } = 100m;
    public decimal PassingMarks { get; set; } = 50m;
    public DifficultyLevel DefaultDifficulty { get; set; } = DifficultyLevel.Medium;
    public SubjectStatus Status { get; set; } = SubjectStatus.Active;

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}

public enum SubjectStatus { Active = 0, Inactive = 1 }

/// <summary>Configurable difficulty levels (seeded Easy/Medium/Difficult/Expert; stored as data elsewhere).</summary>
public enum DifficultyLevel { Easy = 0, Medium = 1, Difficult = 2, Expert = 3 }

/// <summary>
/// Maps a subject into a semester with its weightage and exam eligibility. The set of rows for a semester is
/// its 4–7 subjects; the Exam Setter later includes/excludes from these when building a paper.
/// </summary>
public sealed class SemesterSubject
{
    public long SemesterId { get; set; }
    public long SubjectId { get; set; }

    /// <summary>Subject weightage within the semester (percent). Used for distribution in Semester-End papers.</summary>
    public decimal Weightage { get; set; }
    public bool IsExamEligible { get; set; } = true;
    public int DisplayOrder { get; set; }
}
