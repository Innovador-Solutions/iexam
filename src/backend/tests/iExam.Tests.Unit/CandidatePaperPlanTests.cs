using iExam.Modules.Delivery.Application;
using iExam.Modules.Examinations.Domain;
using iExam.Modules.QuestionBank.Domain;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class CandidatePaperPlanTests
{
    private static SnapshotQuestionInfo Q(long id, long rule, long subject, int opts, int correctMask, QuestionType type = QuestionType.SingleChoice)
        => new(id, id, rule, subject, (int)subject, type, opts, correctMask, Marks: 2m, NegativeMarks: 0m, LockOptionOrder: false);

    private static Dictionary<long, List<SnapshotQuestionInfo>> Pool(int easy, int medium)
    {
        var d = new Dictionary<long, List<SnapshotQuestionInfo>>
        {
            [1] = Enumerable.Range(1, easy).Select(i => Q(100 + i, 1, 10, 4, 0b0001)).ToList(),
            [2] = Enumerable.Range(1, medium).Select(i => Q(200 + i, 2, 10, 4, 0b0010)).ToList(),
        };
        return d;
    }

    private static readonly List<RuleBucket> Buckets = [new(1, 3), new(2, 4)];

    [Fact]
    public void Draws_exact_counts_from_each_pool()
    {
        var slots = CandidatePaperPlan.Build(Pool(5, 6), Buckets, OrderingMode.FullShuffle, shuffleOptions: true);
        slots.Count.ShouldBe(7);
        slots.Count(s => s.SnapshotQuestionId is >= 101 and <= 105).ShouldBe(3);
        slots.Count(s => s.SnapshotQuestionId is >= 201 and <= 206).ShouldBe(4);
    }

    [Fact]
    public void Selected_questions_are_distinct_and_slots_are_sequential()
    {
        var slots = CandidatePaperPlan.Build(Pool(5, 6), Buckets, OrderingMode.FullShuffle, true);
        slots.Select(s => s.SnapshotQuestionId).Distinct().Count().ShouldBe(7);
        slots.Select(s => (int)s.SlotNo).OrderBy(x => x).ShouldBe([1, 2, 3, 4, 5, 6, 7]);
    }

    [Fact]
    public void Option_order_is_always_a_permutation_of_canonical_indices()
    {
        for (var run = 0; run < 50; run++)
        {
            foreach (var slot in CandidatePaperPlan.Build(Pool(5, 6), Buckets, OrderingMode.FullShuffle, true))
            {
                var order = slot.OptionOrder.Split(',').Select(int.Parse).OrderBy(x => x).ToArray();
                order.ShouldBe(Enumerable.Range(0, slot.OptionCount).ToArray());
            }
        }
    }

    [Fact]
    public void Marks_and_total_are_identical_regardless_of_random_draw()
    {
        for (var run = 0; run < 50; run++)
        {
            var slots = CandidatePaperPlan.Build(Pool(5, 6), Buckets, OrderingMode.FullShuffle, true);
            slots.Sum(s => s.Marks).ShouldBe(14m);          // 7 questions * 2 marks
            slots.ShouldAllBe(s => s.Marks == 2m);
        }
    }

    [Fact]
    public void True_false_options_are_never_shuffled()
    {
        var pool = new Dictionary<long, List<SnapshotQuestionInfo>>
        {
            [1] = [Q(1, 1, 10, 2, 0b01, QuestionType.TrueFalse)]
        };
        var slots = CandidatePaperPlan.Build(pool, [new(1, 1)], OrderingMode.FullShuffle, shuffleOptions: true);
        slots[0].OptionOrder.ShouldBe("0,1");
    }

    [Fact]
    public void Sectioned_shuffle_keeps_subjects_grouped_in_order()
    {
        var pool = new Dictionary<long, List<SnapshotQuestionInfo>>
        {
            [1] = [Q(1, 1, subject: 20, 4, 0b1), Q(2, 1, subject: 20, 4, 0b1)],   // subject order 20
            [2] = [Q(3, 2, subject: 10, 4, 0b1), Q(4, 2, subject: 10, 4, 0b1)],   // subject order 10
        };
        var slots = CandidatePaperPlan.Build(pool, [new(1, 2), new(2, 2)], OrderingMode.SectionedShuffle, true);
        // Subject 10 (lower order) must come before subject 20.
        slots[0].SubjectId.ShouldBe(10);
        slots[1].SubjectId.ShouldBe(10);
        slots[2].SubjectId.ShouldBe(20);
        slots[3].SubjectId.ShouldBe(20);
    }

    [Fact]
    public void Insufficient_pool_throws()
    {
        Should.Throw<InvalidOperationException>(() =>
            CandidatePaperPlan.Build(Pool(2, 6), Buckets, OrderingMode.FullShuffle, true));
    }
}
