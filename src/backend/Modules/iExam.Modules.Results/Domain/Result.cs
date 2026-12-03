using iExam.SharedKernel.Domain;

namespace iExam.Modules.Results.Domain;

public enum ResultOutcome { Pass = 0, Fail = 1, Absent = 2, Disqualified = 3, Withheld = 4 }
public enum ReleaseStatus { Pending = 0, Released = 1, Withheld = 2 }

/// <summary>
/// A candidate's calculated result for an attempt. A filtered unique index keeps exactly one current result
/// per attempt (no duplicates); re-scoring supersedes by raising the revision.
/// </summary>
public sealed class Result : AggregateRoot, IAuditable, ITenantOwned
{
    public long AttemptId { get; set; }
    public long RegistrationId { get; set; }
    public long ExaminationId { get; set; }
    public long StudentId { get; set; }
    public long InstitutionId { get; set; }

    public decimal TotalMarks { get; set; }
    public decimal Obtained { get; set; }
    public decimal Percent { get; set; }
    public ResultOutcome Outcome { get; set; }
    public string? Grade { get; set; }

    public ReleaseStatus ReleaseStatus { get; set; } = ReleaseStatus.Pending;
    public int Revision { get; set; } = 1;
    public bool IsCurrent { get; set; } = true;
    public DateTimeOffset ScoredAtUtc { get; set; }
    public DateTimeOffset? ReleasedAtUtc { get; set; }

    public ICollection<SubjectResult> Subjects { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

public sealed class SubjectResult : Entity
{
    public long ResultId { get; set; }
    public long SubjectId { get; set; }
    public decimal Max { get; set; }
    public decimal Obtained { get; set; }
    public decimal Percent { get; set; }
    public bool Passed { get; set; }
}

public sealed class GradeScheme : Entity
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public bool IsDefault { get; set; }
    public ICollection<GradeBand> Bands { get; set; } = [];
}

public sealed class GradeBand : Entity
{
    public long GradeSchemeId { get; set; }
    public required string Code { get; set; }
    public required string Label { get; set; }
    public decimal MinPercent { get; set; }
}

public sealed class ResultCard : Entity
{
    public long ResultId { get; set; }
    public int Revision { get; set; }
    public long? PdfFileId { get; set; }
    public DateTimeOffset GeneratedAtUtc { get; set; }
}
