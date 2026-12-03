using iExam.Modules.Results.Scoring;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class ScoringEngineTests
{
    private const int TrueFalse = 0;
    private const int Single = 1;
    private const int Multiple = 2;

    private static int Bits(params int[] options)
    {
        var mask = 0;
        foreach (var o in options)
        {
            mask |= 1 << o;
        }

        return mask;
    }

    private static ScoredItem Item(long subject, int type, decimal marks, int[] correct, int[]? selected = null, decimal neg = 0m)
        => new(subject, type, marks, neg, Bits(correct), selected is null ? 0 : Bits(selected));

    // ---------------- Per-question marking ----------------

    [Fact]
    public void Single_correct_scores_full_marks()
    {
        var q = ScoringEngine.ScoreQuestion(Item(1, Single, 4m, [2], [2]), new ScoringPolicy());
        q.ShouldBe(4m);
    }

    [Fact]
    public void Single_wrong_scores_zero_without_negative_marking()
    {
        var q = ScoringEngine.ScoreQuestion(Item(1, Single, 4m, [2], [1], neg: 1m), new ScoringPolicy { NegativeMarking = false });
        q.ShouldBe(0m);
    }

    [Fact]
    public void Single_wrong_applies_negative_marks_when_enabled()
    {
        var q = ScoringEngine.ScoreQuestion(Item(1, Single, 4m, [2], [1], neg: 1m), new ScoringPolicy { NegativeMarking = true });
        q.ShouldBe(-1m);
    }

    [Fact]
    public void Unanswered_never_penalised()
    {
        var q = ScoringEngine.ScoreQuestion(Item(1, Single, 4m, [2], selected: null, neg: 1m), new ScoringPolicy { NegativeMarking = true });
        q.ShouldBe(0m);
    }

    [Fact]
    public void TrueFalse_exact_match_scores_full()
    {
        var q = ScoringEngine.ScoreQuestion(Item(1, TrueFalse, 2m, [0], [0]), new ScoringPolicy());
        q.ShouldBe(2m);
    }

    [Fact]
    public void Multiple_all_or_nothing_requires_exact_set()
    {
        var policy = new ScoringPolicy { MultiAnswerPolicy = MultiAnswerPolicy.AllOrNothing };
        ScoringEngine.ScoreQuestion(Item(1, Multiple, 5m, [0, 2], [0, 2]), policy).ShouldBe(5m);
        ScoringEngine.ScoreQuestion(Item(1, Multiple, 5m, [0, 2], [0]), policy).ShouldBe(0m);
    }

    [Fact]
    public void Multiple_partial_no_wrong_awards_proportion_with_no_wrong_selection()
    {
        var policy = new ScoringPolicy { MultiAnswerPolicy = MultiAnswerPolicy.PartialNoWrong };
        // 1 of 2 correct selected, none wrong => half marks.
        ScoringEngine.ScoreQuestion(Item(1, Multiple, 6m, [0, 2], [0]), policy).ShouldBe(3m);
    }

    [Fact]
    public void Multiple_partial_no_wrong_any_wrong_selection_voids()
    {
        var policy = new ScoringPolicy { MultiAnswerPolicy = MultiAnswerPolicy.PartialNoWrong, NegativeMarking = true };
        // one wrong option selected => -neg
        ScoringEngine.ScoreQuestion(Item(1, Multiple, 6m, [0, 2], [0, 1], neg: 2m), policy).ShouldBe(-2m);
    }

    [Fact]
    public void Multiple_partial_with_penalty_nets_correct_minus_wrong()
    {
        var policy = new ScoringPolicy { MultiAnswerPolicy = MultiAnswerPolicy.PartialWithPenalty };
        // k=2 correct, c=2 right, w=1 wrong => 6 * (2-1)/2 = 3
        ScoringEngine.ScoreQuestion(Item(1, Multiple, 6m, [0, 2], [0, 2, 1]), policy).ShouldBe(3m);
    }

    [Fact]
    public void Multiple_partial_with_penalty_honours_question_floor()
    {
        var policy = new ScoringPolicy { MultiAnswerPolicy = MultiAnswerPolicy.PartialWithPenalty, QuestionFloor = 0m };
        // c=0, w=2 => 6 * (0-2)/2 = -6, floored to 0
        ScoringEngine.ScoreQuestion(Item(1, Multiple, 6m, [0, 2], [1, 3]), policy).ShouldBe(0m);
    }

    // ---------------- Aggregation & outcome ----------------

    [Fact]
    public void Standard_pass_requires_overall_and_every_subject_minimum()
    {
        // Subject 1: 8/10 (80%), Subject 2: 4/10 (40%). Subject min 50% => subject 2 fails => overall Fail.
        var items = new[]
        {
            Item(1, Single, 10m, [0], [0]),             // 10/10 subject 1
            Item(2, Single, 10m, [0], [1]),             // 0/10 subject 2
        };
        var policy = new ScoringPolicy
        {
            PassingPercent = 40m,
            SubjectMinPassPercent = new Dictionary<long, decimal> { [1] = 50m, [2] = 50m }
        };

        var r = ScoringEngine.Score(items, policy, AttemptDisposition.Scored);
        r.Obtained.ShouldBe(10m);
        r.Percent.ShouldBe(50m);
        r.Subjects.Single(s => s.SubjectId == 2).Passed.ShouldBeFalse();
        r.Outcome.ShouldBe(Outcome.Fail);     // subject gate fails even though overall >= passing
    }

    [Fact]
    public void Standard_pass_when_overall_and_all_subjects_clear()
    {
        var items = new[]
        {
            Item(1, Single, 10m, [0], [0]),
            Item(2, Single, 10m, [0], [0]),
        };
        var policy = new ScoringPolicy
        {
            PassingPercent = 50m,
            SubjectMinPassPercent = new Dictionary<long, decimal> { [1] = 50m, [2] = 50m },
            GradeBands = [new("A", "A", 80m), new("B", "B", 60m), new("F", "Fail", 0m)]
        };

        var r = ScoringEngine.Score(items, policy, AttemptDisposition.Scored);
        r.Percent.ShouldBe(100m);
        r.Outcome.ShouldBe(Outcome.Pass);
        r.Grade.ShouldBe("A");
    }

    [Fact]
    public void Comprehensive_uses_overall_aggregate_only_and_ignores_subject_gate()
    {
        // Subject 2 scores 0 (would fail a subject gate) but overall 50% >= comprehensive pass => Pass.
        var items = new[]
        {
            Item(1, Single, 10m, [0], [0]),   // 10
            Item(2, Single, 10m, [0], [1]),   // 0
        };
        var policy = new ScoringPolicy
        {
            IsComprehensive = true,
            ComprehensivePassPercent = 50m,
            SubjectMinPassPercent = new Dictionary<long, decimal> { [1] = 50m, [2] = 50m }
        };

        var r = ScoringEngine.Score(items, policy, AttemptDisposition.Scored);
        r.Percent.ShouldBe(50m);
        r.Outcome.ShouldBe(Outcome.Pass);
    }

    [Fact]
    public void Absent_and_disqualified_short_circuit_outcome()
    {
        var items = new[] { Item(1, Single, 10m, [0], [0]) };
        ScoringEngine.Score(items, new ScoringPolicy(), AttemptDisposition.Absent).Outcome.ShouldBe(Outcome.Absent);
        ScoringEngine.Score(items, new ScoringPolicy(), AttemptDisposition.Disqualified).Outcome.ShouldBe(Outcome.Disqualified);
    }

    [Fact]
    public void Total_floor_prevents_negative_aggregate()
    {
        var items = new[]
        {
            Item(1, Single, 4m, [0], [1], neg: 10m),
            Item(1, Single, 4m, [0], [1], neg: 10m),
        };
        var policy = new ScoringPolicy { NegativeMarking = true, TotalFloor = 0m };
        var r = ScoringEngine.Score(items, policy, AttemptDisposition.Scored);
        r.Obtained.ShouldBe(0m);
        r.Outcome.ShouldBe(Outcome.Fail);
    }

    [Fact]
    public void Empty_paper_scores_zero_without_dividing_by_zero()
    {
        var r = ScoringEngine.Score([], new ScoringPolicy(), AttemptDisposition.Scored);
        r.TotalMarks.ShouldBe(0m);
        r.Percent.ShouldBe(0m);
    }
}
