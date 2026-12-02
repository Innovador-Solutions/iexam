using System.Security.Cryptography;
using iExam.Modules.Examinations.Domain;

namespace iExam.Modules.Delivery.Application;

/// <summary>One snapshot question available for selection, with its canonical correct-option bitmask.</summary>
public sealed record SnapshotQuestionInfo(
    long SnapshotQuestionId, long QuestionVersionId, long RuleId, long SubjectId,
    int SubjectOrder, QuestionBank.Domain.QuestionType Type, int OptionCount, int CorrectMask,
    decimal Marks, decimal NegativeMarks, bool LockOptionOrder);

/// <summary>A selection bucket: how many questions to draw from a rule's pool.</summary>
public sealed record RuleBucket(long RuleId, int QuestionCount);

/// <summary>A generated slot on a candidate's paper.</summary>
public sealed record GeneratedSlot(
    short SlotNo, long SnapshotQuestionId, long QuestionVersionId, long SubjectId,
    QuestionBank.Domain.QuestionType Type, byte OptionCount, string OptionOrder,
    int CorrectMask, decimal Marks, decimal NegativeMarks);

/// <summary>
/// Pure per-candidate paper construction (docs/06 §1): draw the required count from each rule's pool with a
/// CSPRNG, order the questions per the paper's ordering mode, and shuffle each question's options (except
/// True/False and locked/≤2-option questions). Structure — subject/difficulty counts, marks and total — is
/// identical for every candidate; only the selection and ordering differ. The option order is a permutation
/// of the canonical indices; the correct-answer mapping is carried by <see cref="GeneratedSlot.CorrectMask"/>
/// in canonical space, so shuffling can never corrupt it.
/// </summary>
public static class CandidatePaperPlan
{
    public static IReadOnlyList<GeneratedSlot> Build(
        IReadOnlyDictionary<long, List<SnapshotQuestionInfo>> poolByRule,
        IReadOnlyList<RuleBucket> buckets,
        OrderingMode orderingMode,
        bool shuffleOptions)
    {
        var picked = new List<SnapshotQuestionInfo>();
        foreach (var bucket in buckets)
        {
            var pool = poolByRule.TryGetValue(bucket.RuleId, out var list) ? new List<SnapshotQuestionInfo>(list) : [];
            if (pool.Count < bucket.QuestionCount)
            {
                throw new InvalidOperationException(
                    $"Rule {bucket.RuleId} pool has {pool.Count} questions but {bucket.QuestionCount} required.");
            }

            picked.AddRange(TakeRandom(pool, bucket.QuestionCount));
        }

        IEnumerable<SnapshotQuestionInfo> ordered = orderingMode switch
        {
            OrderingMode.FullShuffle => Shuffle(picked),
            OrderingMode.SectionedShuffle => picked
                .GroupBy(q => q.SubjectOrder).OrderBy(g => g.Key)
                .SelectMany(g => Shuffle(g.ToList())),
            OrderingMode.Fixed => picked.OrderBy(q => q.SubjectOrder).ThenBy(q => q.QuestionVersionId),
            _ => picked
        };

        short slot = 1;
        var slots = new List<GeneratedSlot>(picked.Count);
        foreach (var q in ordered)
        {
            slots.Add(new GeneratedSlot(
                slot++, q.SnapshotQuestionId, q.QuestionVersionId, q.SubjectId, q.Type,
                (byte)q.OptionCount, BuildOptionOrder(q, shuffleOptions), q.CorrectMask, q.Marks, q.NegativeMarks));
        }

        return slots;
    }

    /// <summary>Comma-separated canonical indices in display order, e.g. "2,0,3,1".</summary>
    private static string BuildOptionOrder(SnapshotQuestionInfo q, bool shuffleOptions)
    {
        var order = Enumerable.Range(0, q.OptionCount).ToList();
        var canShuffle = shuffleOptions
            && !q.LockOptionOrder
            && q.Type != QuestionBank.Domain.QuestionType.TrueFalse
            && q.OptionCount >= 3;
        if (canShuffle)
        {
            order = Shuffle(order).ToList();
        }

        return string.Join(',', order);
    }

    private static List<T> TakeRandom<T>(List<T> source, int count)
    {
        // Partial Fisher–Yates: shuffle the first `count` positions, take them.
        for (var i = 0; i < count; i++)
        {
            var j = i + RandomNumberGenerator.GetInt32(source.Count - i);
            (source[i], source[j]) = (source[j], source[i]);
        }

        return source.GetRange(0, count);
    }

    private static List<T> Shuffle<T>(List<T> source)
    {
        var list = new List<T>(source);
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list;
    }
}
