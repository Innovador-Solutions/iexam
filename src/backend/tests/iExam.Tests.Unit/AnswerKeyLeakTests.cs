using System.Reflection;
using iExam.Modules.Delivery.Application;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

/// <summary>
/// Guards the rule in docs/04 §7: answer keys must never leave the server. No response DTO returned by the
/// delivery API may expose a question's correctness. (The candidate's own <c>SelectedMask</c> is allowed;
/// the server-only <c>CorrectMask</c> must not appear on any contract type.)
/// </summary>
public sealed class AnswerKeyLeakTests
{
    // The DTOs actually serialized to candidates by the exam-delivery endpoints. Internal server-side types
    // (snapshot/generation records that legitimately carry CorrectMask) are not in this set and are never
    // returned by any candidate endpoint.
    private static readonly Type[] CandidateResponseTypes =
    [
        typeof(PaperResponse), typeof(PaperItem), typeof(PaperOption), typeof(SavedAnswer),
        typeof(StartResponse), typeof(SaveResponse), typeof(SubmitResponse), typeof(LoginResponse)
    ];

    [Fact]
    public void No_candidate_response_contract_exposes_correctness()
    {
        var offenders = new List<string>();
        foreach (var type in CandidateResponseTypes)
        {
            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var name = prop.Name;
                if (name.Contains("Correct", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("AnswerKey", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("CorrectMask", StringComparison.OrdinalIgnoreCase))
                {
                    offenders.Add($"{type.Name}.{name}");
                }
            }
        }

        offenders.ShouldBeEmpty();
    }

    [Fact]
    public void Paper_item_dto_exposes_only_display_fields()
    {
        var props = typeof(PaperItem).GetProperties().Select(p => p.Name).ToArray();
        props.ShouldBe(["SlotNo", "Type", "OptionCount", "OptionOrder", "SubjectId", "Stem", "Options"], ignoreOrder: true);
    }

    [Fact]
    public void Paper_option_dto_exposes_only_index_and_text()
    {
        // The option the candidate sees carries its canonical index (to build the selection mask) and text —
        // never an IsCorrect flag.
        var props = typeof(PaperOption).GetProperties().Select(p => p.Name).ToArray();
        props.ShouldBe(["CanonicalIndex", "Text"], ignoreOrder: true);
    }
}
