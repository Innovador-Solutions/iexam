using iExam.Infrastructure.Audit;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class AuditIntegrityTests
{
    // Builds a valid same-day hash chain the way AuditWriter does: each entry's PrevHash is the prior
    // entry's Hash (empty for the first), and Hash is the canonical content hash.
    private static List<AuditLogEntry> BuildChain(int count, DateTimeOffset day)
    {
        var entries = new List<AuditLogEntry>();
        string prev = string.Empty;
        for (var i = 0; i < count; i++)
        {
            var e = new AuditLogEntry
            {
                Id = i + 1,
                OccurredAtUtc = day.AddMinutes(i),
                ActorType = "Platform",
                ActorId = 100 + i,
                Action = $"thing.changed.{i}",
                EntityType = "Thing",
                EntityPublicId = Guid.NewGuid().ToString(),
                PrevHash = prev,
            };
            e.Hash = AuditIntegrity.Compute(e);
            prev = e.Hash;
            entries.Add(e);
        }

        return entries;
    }

    [Fact]
    public void Verify_reports_an_intact_chain()
    {
        var chain = BuildChain(5, new DateTimeOffset(2026, 1, 2, 9, 0, 0, TimeSpan.Zero));

        var result = AuditIntegrity.Verify(chain);

        result.Intact.ShouldBeTrue();
        result.Checked.ShouldBe(5);
        result.BrokenAtId.ShouldBeNull();
    }

    [Fact]
    public void Verify_detects_tampered_content()
    {
        var chain = BuildChain(5, new DateTimeOffset(2026, 1, 2, 9, 0, 0, TimeSpan.Zero));
        // Mutate a field after the hash was computed — the stored hash no longer matches the content.
        chain[2].Reason = "sneaky edit";

        var result = AuditIntegrity.Verify(chain);

        result.Intact.ShouldBeFalse();
        result.BrokenAtId.ShouldBe(3);
        result.Kind.ShouldBe("content");
    }

    [Fact]
    public void Verify_detects_a_broken_chain_link()
    {
        var chain = BuildChain(5, new DateTimeOffset(2026, 1, 2, 9, 0, 0, TimeSpan.Zero));
        // Remove an entry: the following entry's PrevHash now points at a hash that is no longer present.
        chain.RemoveAt(2);

        var result = AuditIntegrity.Verify(chain);

        result.Intact.ShouldBeFalse();
        result.Kind.ShouldBe("chain-link");
    }

    [Fact]
    public void Verify_resets_the_chain_at_the_day_boundary()
    {
        // Two separate per-day chains concatenated: each day starts with an empty PrevHash.
        var day1 = BuildChain(3, new DateTimeOffset(2026, 1, 2, 23, 0, 0, TimeSpan.Zero));
        var day2 = BuildChain(3, new DateTimeOffset(2026, 1, 3, 1, 0, 0, TimeSpan.Zero));
        foreach (var (e, idx) in day2.Select((e, idx) => (e, idx)))
        {
            e.Id = 100 + idx;
        }

        var result = AuditIntegrity.Verify([.. day1, .. day2]);

        result.Intact.ShouldBeTrue();
        result.Checked.ShouldBe(6);
    }
}
