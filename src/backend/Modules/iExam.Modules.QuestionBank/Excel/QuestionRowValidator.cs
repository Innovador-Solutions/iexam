using System.Globalization;
using iExam.Modules.QuestionBank.Domain;

namespace iExam.Modules.QuestionBank.Excel;

public sealed record RowError(int RowNumber, string? Column, string Message, string? RawValue);

/// <summary>Result of validating one row: either a ready-to-insert draft (+code) or a list of errors.</summary>
public sealed record RowValidation(int RowNumber, string? Code, QuestionDraft? Draft, IReadOnlyList<RowError> Errors)
{
    public bool IsValid => Errors.Count == 0 && Draft is not null;
}

/// <summary>Validates a parsed import row for one question type against the chosen subject. Pure/testable.</summary>
public static class QuestionRowValidator
{
    private static readonly char[] OptionLetters = ['A', 'B', 'C', 'D', 'E'];

    public static RowValidation Validate(ParsedRow row, QuestionType type, string subjectCode)
    {
        var errors = new List<RowError>();
        void Err(string column, string message, string? raw = null) => errors.Add(new RowError(row.RowNumber, column, message, raw));

        var code = row.Get(QuestionColumns.QuestionCode);
        if (string.IsNullOrWhiteSpace(code))
        {
            Err(QuestionColumns.QuestionCode, "Question Code is required.");
        }

        var rowSubject = row.Get(QuestionColumns.SubjectCode);
        if (!string.Equals(rowSubject, subjectCode, StringComparison.OrdinalIgnoreCase))
        {
            Err(QuestionColumns.SubjectCode, $"Subject Code must be '{subjectCode}' for this import.", rowSubject);
        }

        var text = row.Get(QuestionColumns.Question);
        if (string.IsNullOrWhiteSpace(text))
        {
            Err(QuestionColumns.Question, "Question text is required.");
        }

        var difficulty = ParseDifficulty(row.Get(QuestionColumns.Difficulty), out var difficultyOk);
        if (!difficultyOk)
        {
            Err(QuestionColumns.Difficulty, "Difficulty must be Easy, Medium, Difficult or Expert.", row.Get(QuestionColumns.Difficulty));
        }

        var marks = ParseDecimal(row.Get(QuestionColumns.Marks));
        if (marks is null or <= 0)
        {
            Err(QuestionColumns.Marks, "Marks must be a number greater than 0.", row.Get(QuestionColumns.Marks));
        }

        var negativeRaw = row.Get(QuestionColumns.NegativeMarks);
        var negative = string.IsNullOrWhiteSpace(negativeRaw) ? 0m : ParseDecimal(negativeRaw);
        if (negative is null or < 0)
        {
            Err(QuestionColumns.NegativeMarks, "Negative Marks must be 0 or greater.", negativeRaw);
        }

        var options = BuildOptions(row, type, errors);

        if (errors.Count > 0)
        {
            return new RowValidation(row.RowNumber, code, null, errors);
        }

        var draft = new QuestionDraft
        {
            Type = type,
            Text = text!,
            Difficulty = difficulty,
            Marks = marks!.Value,
            NegativeMarks = negative!.Value,
            Explanation = row.Get(QuestionColumns.Explanation),
            Options = options
        };

        foreach (var contentError in QuestionContent.Validate(draft))
        {
            Err(null!, contentError);
        }

        return errors.Count > 0
            ? new RowValidation(row.RowNumber, code, null, errors)
            : new RowValidation(row.RowNumber, code, draft, []);
    }

    private static List<OptionDraft> BuildOptions(ParsedRow row, QuestionType type, List<RowError> errors)
    {
        void Err(string column, string message, string? raw = null) => errors.Add(new RowError(row.RowNumber, column, message, raw));

        if (type == QuestionType.TrueFalse)
        {
            var ans = row.Get(QuestionColumns.CorrectAnswer)?.Trim().ToUpperInvariant();
            if (ans is not ("TRUE" or "FALSE"))
            {
                Err(QuestionColumns.CorrectAnswer, "Correct Answer must be TRUE or FALSE.", row.Get(QuestionColumns.CorrectAnswer));
                return [];
            }

            return [new OptionDraft("True", "True", ans == "TRUE"), new OptionDraft("False", "False", ans == "FALSE")];
        }

        // Single / Multiple: gather provided options A–E.
        var provided = new List<(char Letter, string Text)>();
        for (var i = 0; i < OptionLetters.Length; i++)
        {
            var val = row.Get(QuestionColumns.OptionCols[i]);
            if (!string.IsNullOrWhiteSpace(val))
            {
                provided.Add((OptionLetters[i], val.Trim()));
            }
        }

        var correctLetters = new HashSet<char>();
        if (type == QuestionType.SingleChoice)
        {
            var c = row.Get(QuestionColumns.CorrectOption)?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(c) || c.Length != 1 || !OptionLetters.Contains(c[0]))
            {
                Err(QuestionColumns.CorrectOption, "Correct Option must be a single letter A–E.", row.Get(QuestionColumns.CorrectOption));
            }
            else
            {
                correctLetters.Add(c[0]);
            }
        }
        else // MultipleChoice
        {
            var raw = row.Get(QuestionColumns.CorrectOptions);
            var parts = (raw ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 0)
            {
                Err(QuestionColumns.CorrectOptions, "Correct Options must list at least one letter (e.g. A,C).", raw);
            }

            foreach (var p in parts)
            {
                var up = p.ToUpperInvariant();
                if (up.Length != 1 || !OptionLetters.Contains(up[0]))
                {
                    Err(QuestionColumns.CorrectOptions, $"'{p}' is not a valid option letter (A–E).", raw);
                }
                else
                {
                    correctLetters.Add(up[0]);
                }
            }
        }

        foreach (var letter in correctLetters.Where(letter => provided.All(p => p.Letter != letter)))
        {
            Err("Correct", $"Correct option '{letter}' has no matching option text.");
        }

        return provided.Select(p => new OptionDraft(p.Letter.ToString(), p.Text, correctLetters.Contains(p.Letter))).ToList();
    }

    private static Difficulty ParseDifficulty(string? value, out bool ok)
    {
        ok = true;
        switch (value?.Trim().ToLowerInvariant())
        {
            case "easy": return Difficulty.Easy;
            case "medium": return Difficulty.Medium;
            case "difficult": return Difficulty.Difficult;
            case "expert": return Difficulty.Expert;
            default: ok = false; return Difficulty.Medium;
        }
    }

    private static decimal? ParseDecimal(string? s)
        => decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;
}
