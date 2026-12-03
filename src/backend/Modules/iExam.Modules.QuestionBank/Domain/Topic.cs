using iExam.SharedKernel.Domain;

namespace iExam.Modules.QuestionBank.Domain;

/// <summary>A topic/subtopic within a subject, for organizing and pool-selecting questions.</summary>
public sealed class Topic : Entity, IAuditable
{
    public long SubjectId { get; set; }
    public long? ParentTopicId { get; set; }
    public required string Name { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    long? IAuditable.CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

public sealed class Tag : Entity
{
    public required string Name { get; set; }
}

public sealed class QuestionTag
{
    public long QuestionVersionId { get; set; }
    public long TagId { get; set; }
}

public enum ImportStatus { Validating = 0, Previewed = 1, Committed = 2, Failed = 3 }

/// <summary>A question-bank Excel import run: tracks counts and links to the per-row errors.</summary>
public sealed class ImportJob : Entity, IAuditable
{
    public long SubjectId { get; set; }
    public QuestionType QuestionType { get; set; }
    public ImportStatus Status { get; set; } = ImportStatus.Validating;
    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int ErrorRows { get; set; }
    public int ImportedRows { get; set; }
    public long? FileObjectId { get; set; }

    public ICollection<ImportRowError> Errors { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    DateTimeOffset? IAuditable.ModifiedAtUtc { get; set; }
    long? IAuditable.ModifiedBy { get; set; }
}

/// <summary>A validation failure for one import row (reported back and in the downloadable error report).</summary>
public sealed class ImportRowError : Entity
{
    public long ImportJobId { get; set; }
    public int RowNumber { get; set; }
    public string? Column { get; set; }
    public required string Message { get; set; }
    public string? RawValue { get; set; }
}
