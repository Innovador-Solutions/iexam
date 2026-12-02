namespace iExam.Modules.Examinations.Domain;

public sealed record AllocationItem<TKey>(TKey Key, decimal WeightPercent, int DisplayOrder);
public sealed record AllocationResult<TKey>(TKey Key, int Count, decimal Quota, int Floor, decimal Remainder);

/// <summary>
/// Largest-remainder (Hamilton) apportionment, used to turn subject/difficulty weightages into whole question
/// counts whose sum exactly equals the required total (docs/07 §1.1). Deterministic tie-break: larger
/// remainder, then larger weight, then earlier display order.
/// </summary>
public static class DistributionAllocator
{
    public static IReadOnlyList<AllocationResult<TKey>> Allocate<TKey>(int total, IReadOnlyList<AllocationItem<TKey>> items)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(total);

        if (items.Count == 0)
        {
            return [];
        }

        var computed = items.Select(i =>
        {
            var quota = total * i.WeightPercent / 100m;
            var floor = (int)Math.Floor(quota);
            return new { i.Key, i.WeightPercent, i.DisplayOrder, quota, floor, remainder = quota - Math.Floor(quota) };
        }).ToList();

        var allocated = computed.Select(c => c.floor).Sum();
        var seatsLeft = total - allocated;

        // Rank for the leftover seats; items with zero weight never receive one.
        var ranked = computed
            .Where(c => c.WeightPercent > 0)
            .OrderByDescending(c => c.remainder)
            .ThenByDescending(c => c.WeightPercent)
            .ThenBy(c => c.DisplayOrder)
            .ToList();

        var bonus = new HashSet<TKey>();
        for (var i = 0; i < seatsLeft && i < ranked.Count; i++)
        {
            bonus.Add(ranked[i].Key);
        }

        return computed
            .Select(c => new AllocationResult<TKey>(
                c.Key,
                c.floor + (bonus.Contains(c.Key) ? 1 : 0),
                c.quota, c.floor, c.remainder))
            .ToList();
    }
}
