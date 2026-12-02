namespace iExam.Modules.Delivery.Domain;

/// <summary>
/// A candidate's assigned, persisted question set (generated before the exam). Stable across reconnects — the
/// same slots and option orders are always reloaded, never regenerated.
/// </summary>
public sealed class CandidatePaper
{
    public long Id { get; set; }
    public long RegistrationId { get; set; }
    public DateTimeOffset GeneratedAtUtc { get; set; }
    public byte[] OrderHash { get; set; } = [];
    public ICollection<CandidatePaperItem> Items { get; set; } = [];
}

/// <summary>
/// One slot of a candidate paper. <see cref="OptionOrder"/> maps display position -&gt; canonical option index;
/// <see cref="CorrectMask"/> is the canonical correct-option bitmask and is SERVER-ONLY — it is never mapped
/// into any API response (enforced by architecture test).
/// </summary>
public sealed class CandidatePaperItem
{
    public long CandidatePaperId { get; set; }
    public short SlotNo { get; set; }
    public long SnapshotQuestionId { get; set; }
    public long SubjectId { get; set; }
    public QuestionType Type { get; set; }
    public byte OptionCount { get; set; }

    /// <summary>Comma-separated canonical indices in display order, e.g. "2,0,3,1".</summary>
    public required string OptionOrder { get; set; }

    public decimal Marks { get; set; }
    public decimal NegativeMarks { get; set; }

    /// <summary>Canonical correct-option bitmask (bit i set =&gt; canonical option i is correct). Server-only.</summary>
    public int CorrectMask { get; set; }
}

public enum QuestionType
{
    TrueFalse = 0,
    SingleChoice = 1,
    MultipleChoice = 2
}

/// <summary>A candidate's current answer for a slot (one row per slot; last-writer-by-sequence wins).</summary>
public sealed class CandidateAnswer
{
    public long AttemptId { get; set; }
    public short SlotNo { get; set; }

    /// <summary>Selected canonical-option bitmask (translated server-side from display positions).</summary>
    public int SelectedMask { get; set; }
    public bool MarkedForReview { get; set; }
    public int ClientSeq { get; set; }
    public DateTimeOffset SavedAtUtc { get; set; }
}
