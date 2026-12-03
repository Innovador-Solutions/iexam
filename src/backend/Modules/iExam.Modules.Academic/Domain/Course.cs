using iExam.SharedKernel.Domain;

namespace iExam.Modules.Academic.Domain;

/// <summary>A course/diploma offered by the Board. Board-managed master data (not tenant-owned).</summary>
public sealed class Course : AggregateRoot, IAuditable, ISoftDeletable
{
    public required string Code { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public QualificationType QualificationType { get; set; } = QualificationType.Diploma;
    public CourseStatus Status { get; set; } = CourseStatus.Active;

    public ICollection<CourseVersion> Versions { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}

public enum QualificationType { Certificate = 0, Diploma = 1, AdvancedDiploma = 2, Other = 3 }
public enum CourseStatus { Active = 0, Inactive = 1, Retired = 2 }

/// <summary>
/// A versioned curriculum of a course. The number of semesters is configurable per version (never hard-coded):
/// Certificate = 1, various diplomas = 2/4/5/6, etc.
/// </summary>
public sealed class CourseVersion : AggregateRoot, IAuditable
{
    public long CourseId { get; set; }
    public int VersionNo { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public int SemesterCount { get; set; }
    public CourseVersionStatus Status { get; set; } = CourseVersionStatus.Draft;

    public ICollection<Semester> Semesters { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

public enum CourseVersionStatus { Draft = 0, Published = 1, Retired = 2 }

/// <summary>A semester/term within a course version. Holds 4–7 subjects (via <see cref="SemesterSubject"/>).</summary>
public sealed class Semester : AggregateRoot, IAuditable
{
    public long CourseVersionId { get; set; }
    public int Number { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }

    /// <summary>Overall passing percentage for this semester's own Semester-End exam (default from Board settings).</summary>
    public decimal PassingPercent { get; set; } = 50m;

    public ICollection<SemesterSubject> Subjects { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}
