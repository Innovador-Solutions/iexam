using iExam.SharedKernel.Domain;

namespace iExam.Modules.Examinations.Domain;

/// <summary>
/// The immutable question set frozen when a paper version is approved. Copies the full content of every
/// question the paper can use (the whole pool for Pool mode; the fixed list for Fixed mode), so later edits to
/// the question bank never change an approved paper. Tamper-evident via <see cref="SnapshotHash"/>.
/// </summary>
public sealed class PaperSnapshot : Entity
{
    public long PaperVersionId { get; set; }
    public DateTimeOffset FrozenAtUtc { get; set; }
    public byte[] SnapshotHash { get; set; } = [];
    public int PoolSize { get; set; }
    public ICollection<SnapshotQuestion> Questions { get; set; } = [];
}

public sealed class SnapshotQuestion : Entity
{
    public long SnapshotId { get; set; }
    public long QuestionVersionId { get; set; }
    public long? RuleId { get; set; }
    public long SubjectId { get; set; }
    public QuestionBank.Domain.Difficulty Difficulty { get; set; }
    public QuestionBank.Domain.QuestionType Type { get; set; }
    public required string Text { get; set; }
    public decimal Marks { get; set; }
    public decimal NegativeMarks { get; set; }
    public bool LockOptionOrder { get; set; }
    public ICollection<SnapshotOption> Options { get; set; } = [];
}

/// <summary>A snapshot option. <see cref="IsCorrect"/> is server-only and never leaves the server.</summary>
public sealed class SnapshotOption : Entity
{
    public long SnapshotQuestionId { get; set; }
    public byte CanonicalIndex { get; set; }
    public required string Text { get; set; }
    public bool IsCorrect { get; set; }
}
