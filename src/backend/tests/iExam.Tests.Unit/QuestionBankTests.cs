using iExam.Modules.QuestionBank.Domain;
using iExam.Modules.QuestionBank.Excel;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class QuestionContentTests
{
    private static QuestionDraft Single(params (string, bool)[] opts) => new()
    {
        Type = QuestionType.SingleChoice,
        Text = "Pick one",
        Options = opts.Select(o => new OptionDraft(o.Item1, o.Item1, o.Item2)).ToList()
    };

    [Fact]
    public void Single_choice_with_exactly_one_correct_is_valid()
        => QuestionContent.Validate(Single(("A", true), ("B", false), ("C", false))).ShouldBeEmpty();

    [Fact]
    public void Single_choice_with_two_correct_is_invalid()
        => QuestionContent.Validate(Single(("A", true), ("B", true))).ShouldNotBeEmpty();

    [Fact]
    public void True_false_requires_exactly_two_options()
    {
        var draft = new QuestionDraft
        {
            Type = QuestionType.TrueFalse,
            Text = "x",
            Options = [new("True", "True", true)]
        };
        QuestionContent.Validate(draft).ShouldNotBeEmpty();
    }

    [Fact]
    public void Multiple_choice_requires_at_least_one_correct()
    {
        var draft = Single(("A", false), ("B", false)) with { Type = QuestionType.MultipleChoice };
        QuestionContent.Validate(draft).ShouldNotBeEmpty();
    }

    [Fact]
    public void Hash_is_option_order_independent()
    {
        var a = QuestionContent.ComputeHash(Single(("A", true), ("B", false), ("C", false)));
        var b = QuestionContent.ComputeHash(Single(("C", false), ("B", false), ("A", true)));
        a.ShouldBe(b);
    }

    [Fact]
    public void Hash_changes_when_correctness_changes()
    {
        var a = QuestionContent.ComputeHash(Single(("A", true), ("B", false)));
        var b = QuestionContent.ComputeHash(Single(("A", false), ("B", true)));
        a.ShouldNotBe(b);
    }
}

public sealed class QuestionRowValidatorTests
{
    private static ParsedRow Row(params (string Col, string? Val)[] cells)
        => new(5, cells.ToDictionary(c => c.Col, c => c.Val, StringComparer.OrdinalIgnoreCase));

    [Fact]
    public void Valid_true_false_row_produces_a_draft()
    {
        var row = Row(
            (QuestionColumns.QuestionCode, "Q1"), (QuestionColumns.SubjectCode, "CS-101"),
            (QuestionColumns.Question, "The sky is blue."), (QuestionColumns.Difficulty, "Easy"),
            (QuestionColumns.Marks, "1"), (QuestionColumns.CorrectAnswer, "TRUE"));
        var result = QuestionRowValidator.Validate(row, QuestionType.TrueFalse, "CS-101");
        result.IsValid.ShouldBeTrue();
        result.Draft!.Options.Count(o => o.IsCorrect).ShouldBe(1);
    }

    [Fact]
    public void Subject_code_mismatch_is_reported()
    {
        var row = Row(
            (QuestionColumns.QuestionCode, "Q1"), (QuestionColumns.SubjectCode, "WRONG"),
            (QuestionColumns.Question, "x"), (QuestionColumns.Difficulty, "Easy"),
            (QuestionColumns.Marks, "1"), (QuestionColumns.CorrectAnswer, "TRUE"));
        var result = QuestionRowValidator.Validate(row, QuestionType.TrueFalse, "CS-101");
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.Column == QuestionColumns.SubjectCode);
    }

    [Fact]
    public void Invalid_difficulty_is_reported()
    {
        var row = Row(
            (QuestionColumns.QuestionCode, "Q1"), (QuestionColumns.SubjectCode, "CS-101"),
            (QuestionColumns.Question, "x"), (QuestionColumns.Difficulty, "SuperHard"),
            (QuestionColumns.Marks, "1"), (QuestionColumns.CorrectAnswer, "TRUE"));
        QuestionRowValidator.Validate(row, QuestionType.TrueFalse, "CS-101")
            .Errors.ShouldContain(e => e.Column == QuestionColumns.Difficulty);
    }

    [Fact]
    public void Single_choice_correct_letter_without_option_text_is_reported()
    {
        var row = Row(
            (QuestionColumns.QuestionCode, "Q1"), (QuestionColumns.SubjectCode, "CS-101"),
            (QuestionColumns.Question, "x"), (QuestionColumns.Difficulty, "Easy"), (QuestionColumns.Marks, "1"),
            (QuestionColumns.OptionA, "alpha"), (QuestionColumns.OptionB, "beta"),
            (QuestionColumns.CorrectOption, "C"));  // C has no text
        QuestionRowValidator.Validate(row, QuestionType.SingleChoice, "CS-101")
            .IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Multiple_choice_maps_comma_separated_correct_options()
    {
        var row = Row(
            (QuestionColumns.QuestionCode, "Q1"), (QuestionColumns.SubjectCode, "CS-101"),
            (QuestionColumns.Question, "x"), (QuestionColumns.Difficulty, "Medium"), (QuestionColumns.Marks, "2"),
            (QuestionColumns.OptionA, "a"), (QuestionColumns.OptionB, "b"), (QuestionColumns.OptionC, "c"),
            (QuestionColumns.OptionD, "d"), (QuestionColumns.CorrectOptions, "A,C,D"));
        var result = QuestionRowValidator.Validate(row, QuestionType.MultipleChoice, "CS-101");
        result.IsValid.ShouldBeTrue();
        result.Draft!.Options.Count(o => o.IsCorrect).ShouldBe(3);
    }

    [Fact]
    public void Template_parses_back_its_own_headers()
    {
        var bytes = QuestionTemplateBuilder.Build(QuestionType.SingleChoice);
        var rows = QuestionImportParser.Parse(bytes);
        rows.ShouldNotBeEmpty();   // the sample row
        rows[0].Get(QuestionColumns.QuestionCode).ShouldNotBeNull();
    }
}
