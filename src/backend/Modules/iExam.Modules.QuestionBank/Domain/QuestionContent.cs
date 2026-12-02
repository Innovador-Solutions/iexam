using System.Security.Cryptography;
using System.Text;

namespace iExam.Modules.QuestionBank.Domain;

public sealed record OptionDraft(string Label, string Text, bool IsCorrect);

/// <summary>A proposed question's content, independent of persistence — validated and hashed before saving.</summary>
public sealed record QuestionDraft
{
    public required QuestionType Type { get; init; }
    public required string Text { get; init; }
    public Difficulty Difficulty { get; init; } = Difficulty.Medium;
    public decimal Marks { get; init; } = 1m;
    public decimal NegativeMarks { get; init; }
    public string? Explanation { get; init; }
    public IReadOnlyList<OptionDraft> Options { get; init; } = [];
}

/// <summary>Pure validation + content hashing for questions. Shared by the API and the Excel importer.</summary>
public static class QuestionContent
{
    public const int MaxOptions = 5;

    /// <summary>Validates a draft against its type's rules. Returns an empty list when valid.</summary>
    public static IReadOnlyList<string> Validate(QuestionDraft draft)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(draft.Text))
        {
            errors.Add("Question text is required.");
        }

        if (draft.Marks <= 0)
        {
            errors.Add("Marks must be greater than zero.");
        }

        if (draft.NegativeMarks < 0)
        {
            errors.Add("Negative marks cannot be less than zero.");
        }

        var correct = draft.Options.Count(o => o.IsCorrect);

        switch (draft.Type)
        {
            case QuestionType.TrueFalse:
                if (draft.Options.Count != 2)
                {
                    errors.Add("True/False questions must have exactly two options (True and False).");
                }

                if (correct != 1)
                {
                    errors.Add("True/False questions must have exactly one correct answer.");
                }

                break;

            case QuestionType.SingleChoice:
                if (draft.Options.Count is < 2 or > MaxOptions)
                {
                    errors.Add($"Single-choice questions must have between 2 and {MaxOptions} options.");
                }

                if (correct != 1)
                {
                    errors.Add("Single-choice questions must have exactly one correct option.");
                }

                break;

            case QuestionType.MultipleChoice:
                if (draft.Options.Count is < 2 or > MaxOptions)
                {
                    errors.Add($"Multiple-choice questions must have between 2 and {MaxOptions} options.");
                }

                if (correct < 1)
                {
                    errors.Add("Multiple-choice questions must have at least one correct option.");
                }

                break;
        }

        if (draft.Options.Any(o => string.IsNullOrWhiteSpace(o.Text)))
        {
            errors.Add("All provided options must have text.");
        }

        return errors;
    }

    /// <summary>
    /// SHA-256 over the normalized question type, text and options (text + correctness, option-order
    /// independent) for duplicate detection.
    /// </summary>
    public static byte[] ComputeHash(QuestionDraft draft)
    {
        var sb = new StringBuilder();
        sb.Append((int)draft.Type).Append('\u001f');
        sb.Append(Normalize(draft.Text)).Append('\u001f');
        foreach (var opt in draft.Options
            .Select(o => $"{Normalize(o.Text)}={(o.IsCorrect ? 1 : 0)}")
            .OrderBy(s => s, StringComparer.Ordinal))
        {
            sb.Append(opt).Append('\u001e');
        }

        return SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    private static string Normalize(string s) => string.Join(' ', s.Trim().ToLowerInvariant().Split(
        (char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
