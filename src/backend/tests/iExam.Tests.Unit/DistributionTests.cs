using iExam.Modules.Examinations.Domain;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class DistributionAllocatorTests
{
    private static IReadOnlyList<AllocationItem<string>> Items(params (string Key, decimal Weight)[] w)
        => w.Select((x, i) => new AllocationItem<string>(x.Key, x.Weight, i)).ToList();

    [Fact]
    public void Subject_distribution_matches_doc07_worked_example()
    {
        // N=50; Programming 30, Database 25, Networking 20, Web 25 => 15, 13, 10, 12.
        var result = DistributionAllocator.Allocate(50, Items(
            ("Programming", 30m), ("Database", 25m), ("Networking", 20m), ("Web", 25m)))
            .ToDictionary(r => r.Key, r => r.Count);

        result["Programming"].ShouldBe(15);
        result["Database"].ShouldBe(13);
        result["Networking"].ShouldBe(10);
        result["Web"].ShouldBe(12);
        result.Values.Sum().ShouldBe(50);
    }

    [Fact]
    public void Difficulty_distribution_matches_doc07_worked_example()
    {
        // 15 questions; Easy 20, Medium 40, Difficult 30, Expert 10 => 3, 6, 5, 1 (tie to higher weight).
        var result = DistributionAllocator.Allocate(15, Items(
            ("Easy", 20m), ("Medium", 40m), ("Difficult", 30m), ("Expert", 10m)))
            .ToDictionary(r => r.Key, r => r.Count);

        result["Easy"].ShouldBe(3);
        result["Medium"].ShouldBe(6);
        result["Difficult"].ShouldBe(5);
        result["Expert"].ShouldBe(1);
        result.Values.Sum().ShouldBe(15);
    }

    [Fact]
    public void Allocation_always_sums_to_total()
    {
        foreach (var n in new[] { 1, 7, 13, 23, 100, 101 })
        {
            DistributionAllocator.Allocate(n, Items(("A", 33.33m), ("B", 33.33m), ("C", 33.34m)))
                .Sum(r => r.Count).ShouldBe(n);
        }
    }

    [Fact]
    public void Zero_weight_subject_gets_no_questions()
    {
        var result = DistributionAllocator.Allocate(10, Items(("A", 100m), ("B", 0m)))
            .ToDictionary(r => r.Key, r => r.Count);
        result["A"].ShouldBe(10);
        result["B"].ShouldBe(0);
    }

    [Fact]
    public void Equal_weights_break_ties_by_display_order()
    {
        // 1 seat, two equal weights -> earlier display order wins.
        var result = DistributionAllocator.Allocate(1, Items(("First", 50m), ("Second", 50m)))
            .ToDictionary(r => r.Key, r => r.Count);
        result["First"].ShouldBe(1);
        result["Second"].ShouldBe(0);
    }
}
