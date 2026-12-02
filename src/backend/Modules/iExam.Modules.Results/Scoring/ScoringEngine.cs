using System.Numerics;

namespace iExam.Modules.Results.Scoring;

public enum MultiAnswerPolicy { AllOrNothing = 0, PartialNoWrong = 1, PartialWithPenalty = 2 }
public enum Outcome { Pass = 0, Fail = 1, Absent = 2, Disqualified = 3, Withheld = 4 }
public enum AttemptDisposition { Scored = 0, Absent = 1, Disqualified = 2 }

/// <summary>One answered/unanswered question for scoring. Masks are canonical option bitmaps.</summary>
public sealed record ScoredItem(long SubjectId, int Type, decimal Marks, decimal NegativeMarks, int CorrectMask, int SelectedMask);

public sealed record GradeBandSpec(string Code, string Label, decimal MinPercent);

public sealed record ScoringPolicy
{
    public MultiAnswerPolicy MultiAnswerPolicy { get; init; } = MultiAnswerPolicy.AllOrNothing;
    public bool NegativeMarking { get; init; }
    public decimal QuestionFloor { get; init; }              // floor for a single question's score (default 0)
    public decimal TotalFloor { get; init; }                 // floor for the overall obtained marks (default 0)
    public decimal PassingPercent { get; init; } = 50m;
    public decimal? PassingMarks { get; init; }
    public bool IsComprehensive { get; init; }
    public decimal ComprehensivePassPercent { get; init; } = 50m;
    public IReadOnlyDictionary<long, decimal> SubjectMinPassPercent { get; init; } = new Dictionary<long, decimal>();
    public IReadOnlyList<GradeBandSpec> GradeBands { get; init; } = [];
}

public sealed record SubjectScore(long SubjectId, decimal Max, decimal Obtained, decimal Percent, bool Passed);

public sealed record ScoreResult(
    decimal TotalMarks, decimal Obtained, decimal Percent, Outcome Outcome, string? Grade,
    IReadOnlyList<SubjectScore> Subjects);

/// <summary>
/// Pure result calculation (docs/07 §2–§3, docs/11 §7). Per-question marking by type and policy, subject-wise
/// aggregation, pass/fail by the configured criteria, grade band, and the comprehensive overall-aggregate
/// override. Deterministic and side-effect free so it is exhaustively unit-tested; the service layer persists.
/// </summary>
public static class ScoringEngine
{
    public static ScoreResult Score(IReadOnlyList<ScoredItem> items, ScoringPolicy policy, AttemptDisposition disposition)
    {
        var totalMax = items.Sum(i => i.Marks);

        decimal obtained = 0;
        var bySubject = new Dictionary<long, (decimal Max, decimal Obtained)>();
        foreach (var item in items)
        {
            var q = ScoreQuestion(item, policy);
            obtained += q;
            var cur = bySubject.GetValueOrDefault(item.SubjectId);
            bySubject[item.SubjectId] = (cur.Max + item.Marks, cur.Obtained + q);
        }

        obtained = Math.Max(policy.TotalFloor, obtained);
        var percent = totalMax == 0 ? 0 : obtained / totalMax * 100m;

        var subjects = bySubject.Select(kv =>
        {
            var pct = kv.Value.Max == 0 ? 0 : kv.Value.Obtained / kv.Value.Max * 100m;
            var min = policy.SubjectMinPassPercent.GetValueOrDefault(kv.Key, 0m);
            return new SubjectScore(kv.Key, kv.Value.Max, kv.Value.Obtained, Round(pct), pct >= min);
        }).OrderBy(s => s.SubjectId).ToList();

        var outcome = DetermineOutcome(disposition, percent, obtained, subjects, policy);
        var grade = outcome is Outcome.Pass or Outcome.Fail ? Grade(percent, policy.GradeBands) : null;

        return new ScoreResult(totalMax, Round(obtained), Round(percent), outcome, grade, subjects);
    }

    /// <summary>Per-question score per the marking matrix. Marks live on the item (from the paper rule).</summary>
    public static decimal ScoreQuestion(ScoredItem item, ScoringPolicy policy)
    {
        var selected = item.SelectedMask;
        var answered = selected != 0;
        var neg = policy.NegativeMarking ? item.NegativeMarks : 0m;
        var correct = item.CorrectMask;
        var k = BitOperations.PopCount((uint)correct);
        var c = BitOperations.PopCount((uint)(selected & correct));
        var w = BitOperations.PopCount((uint)(selected & ~correct));

        // True/False and Single: exact match or nothing.
        if (item.Type is 0 or 1)
        {
            if (!answered)
            {
                return 0m;
            }

            return selected == correct ? item.Marks : -neg;
        }

        // Multiple choice.
        if (!answered)
        {
            return 0m;
        }

        return policy.MultiAnswerPolicy switch
        {
            MultiAnswerPolicy.AllOrNothing => selected == correct ? item.Marks : -neg,
            MultiAnswerPolicy.PartialNoWrong => w == 0 && k > 0 ? item.Marks * c / k : -neg,
            MultiAnswerPolicy.PartialWithPenalty => Math.Max(policy.QuestionFloor, k > 0 ? item.Marks * (c - w) / k : 0m),
            _ => 0m
        };
    }

    private static Outcome DetermineOutcome(
        AttemptDisposition disposition, decimal percent, decimal obtained,
        IReadOnlyList<SubjectScore> subjects, ScoringPolicy policy)
    {
        if (disposition == AttemptDisposition.Absent)
        {
            return Outcome.Absent;
        }

        if (disposition == AttemptDisposition.Disqualified)
        {
            return Outcome.Disqualified;
        }

        // Comprehensive: overall aggregate only — no per-subject or per-question gate (docs/11 §7).
        if (policy.IsComprehensive)
        {
            return percent >= policy.ComprehensivePassPercent ? Outcome.Pass : Outcome.Fail;
        }

        var overallOk = percent >= policy.PassingPercent
            && (policy.PassingMarks is null || obtained >= policy.PassingMarks.Value);
        var subjectsOk = subjects.All(s => s.Passed);
        return overallOk && subjectsOk ? Outcome.Pass : Outcome.Fail;
    }

    private static string? Grade(decimal percent, IReadOnlyList<GradeBandSpec> bands)
        => bands.OrderByDescending(b => b.MinPercent).FirstOrDefault(b => percent >= b.MinPercent)?.Code;

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
