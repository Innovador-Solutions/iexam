using iExam.SharedKernel.Domain;

namespace iExam.Modules.QuestionBank.Domain;

public enum QuestionType { TrueFalse = 0, SingleChoice = 1, MultipleChoice = 2 }
public enum Difficulty { Easy = 0, Medium = 1, Difficult = 2, Expert = 3 }

/// <summary>
/// Workflow state of a question version: Draft → Submitted → Checked → Approved/Rejected → Archived.
/// A question's content is immutable per version; edits create a new version.
/// </summary>
public enum QuestionStatus { Draft = 0, Submitted = 1, Checked = 2, Approved = 3, Rejected = 4, Archived = 5 }

/// <summary>A question in the bank, scoped to a subject. Carries a pointer to its current version.</summary>
public sealed class Question : AggregateRoot, IAuditable, ISoftDeletable
{
    public required string Code { get; set; }
    public long SubjectId { get; set; }
    public long? CurrentVersionId { get; set; }
    public QuestionStatus Status { get; set; } = QuestionStatus.Draft;

    public ICollection<QuestionVersion> Versions { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}

/// <summary>An immutable content version of a question (text, options, correctness, marks).</summary>
public sealed class QuestionVersion : AggregateRoot, IAuditable
{
    public long QuestionId { get; set; }
    public int VersionNo { get; set; }
    public QuestionType Type { get; set; }
    public required string Text { get; set; }
    public long? ImageFileId { get; set; }
    public Difficulty Difficulty { get; set; } = Difficulty.Medium;
    public decimal Marks { get; set; } = 1m;
    public decimal NegativeMarks { get; set; }
    public long? TopicId { get; set; }
    public bool LockOptionOrder { get; set; }
    public string? Explanation { get; set; }
    public QuestionStatus Status { get; set; } = QuestionStatus.Draft;

    /// <summary>SHA-256 over normalized text + options, for duplicate detection.</summary>
    public byte[] ContentHash { get; set; } = [];

    public long? SetByUserId { get; set; }
    public long? CheckedByUserId { get; set; }
    public string? CheckerComments { get; set; }

    public ICollection<QuestionOption> Options { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

/// <summary>An answer option. Correctness (<see cref="IsCorrect"/>) is bank-side only; never exposed to candidates.</summary>
public sealed class QuestionOption : Entity
{
    public long QuestionVersionId { get; set; }

    /// <summary>Canonical index (0-based); for True/False, 0 = True, 1 = False.</summary>
    public byte CanonicalIndex { get; set; }
    public required string Label { get; set; }
    public required string Text { get; set; }
    public long? ImageFileId { get; set; }
    public bool IsCorrect { get; set; }
}
