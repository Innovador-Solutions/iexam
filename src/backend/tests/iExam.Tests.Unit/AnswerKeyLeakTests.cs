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
    [Fact]
    public void No_delivery_contract_exposes_correctness()
    {
        var contractsAssembly = typeof(PaperResponse).Assembly;
        var responseTypes = contractsAssembly.GetTypes()
            .Where(t => t.Namespace == typeof(PaperResponse).Namespace && t.IsPublic);

        var offenders = new List<string>();
        foreach (var type in responseTypes)
        {
            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var name = prop.Name;
                if (name.Contains("Correct", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("CorrectMask", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("IsCorrect", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("AnswerKey", StringComparison.OrdinalIgnoreCase))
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
        props.ShouldBe(["SlotNo", "Type", "OptionCount", "OptionOrder", "SubjectId"], ignoreOrder: true);
    }
}
