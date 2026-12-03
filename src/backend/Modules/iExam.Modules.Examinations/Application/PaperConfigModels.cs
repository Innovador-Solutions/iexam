using iExam.Modules.Examinations.Domain;
using iExam.Modules.QuestionBank.Domain;

namespace iExam.Modules.Examinations.Application;

public sealed record PaperSubjectInput(long SubjectId, decimal QuestionPercent, decimal MarksPercent, decimal? MinPassPercent, int DisplayOrder);
public sealed record PaperRuleInput(long SubjectId, Difficulty Difficulty, long? TopicId, int QuestionCount, decimal MarksPerQuestion, decimal NegativeMarksPerQuestion);

public sealed record ConfigurePaperInput
{
    public PaperMode PaperMode { get; init; } = PaperMode.Pool;
    public int TotalQuestions { get; init; }
    public decimal TotalMarks { get; init; }
    public decimal PassingPercent { get; init; } = 50m;
    public decimal? ComprehensivePassPercent { get; init; }
    public int DurationMinutes { get; init; } = 90;
    public MultiAnswerPolicy MultiAnswerPolicy { get; init; } = MultiAnswerPolicy.AllOrNothing;
    public bool NegativeMarking { get; init; }
    public OrderingMode OrderingMode { get; init; } = OrderingMode.FullShuffle;
    public bool ShuffleOptions { get; init; } = true;
    public bool AllowBackNavigation { get; init; } = true;
    public IReadOnlyList<long> SemesterIds { get; init; } = [];
    public IReadOnlyList<PaperSubjectInput> Subjects { get; init; } = [];
    public IReadOnlyList<PaperRuleInput> Rules { get; init; } = [];
}

/// <summary>Outcome of validating a paper: structural problems plus the distribution the weightages imply.</summary>
public sealed record PaperValidationResult(
    bool IsValid,
    IReadOnlyList<string> Problems,
    IReadOnlyList<SubjectDistribution> Distribution);

public sealed record SubjectDistribution(long SubjectId, int ExpectedQuestions, int RuleQuestions, decimal RuleMarks);
