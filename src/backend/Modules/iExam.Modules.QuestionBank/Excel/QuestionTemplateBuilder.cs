using ClosedXML.Excel;
using iExam.Modules.QuestionBank.Domain;

namespace iExam.Modules.QuestionBank.Excel;

/// <summary>Builds the downloadable import templates (one per question type) with instructions and a sample row.</summary>
public static class QuestionTemplateBuilder
{
    public static byte[] Build(QuestionType type)
    {
        using var wb = new XLWorkbook();
        BuildInstructions(wb, type);
        BuildDataSheet(wb, type);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void BuildDataSheet(XLWorkbook wb, QuestionType type)
    {
        var ws = wb.Worksheets.Add("Questions");
        var cols = QuestionColumns.For(type);
        for (var i = 0; i < cols.Length; i++)
        {
            ws.Cell(1, i + 1).Value = cols[i];
        }

        var header = ws.Range(1, 1, 1, cols.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.LightGray;
        ws.SheetView.FreezeRows(1);

        WriteSampleRow(ws, type, cols);
        ws.Columns().AdjustToContents();
    }

    private static void WriteSampleRow(IXLWorksheet ws, QuestionType type, string[] cols)
    {
        var sample = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [QuestionColumns.QuestionCode] = "Q-DEMO-001",
            [QuestionColumns.CourseCode] = "DIP-SE",
            [QuestionColumns.Semester] = "1",
            [QuestionColumns.SubjectCode] = "CS-101",
            [QuestionColumns.Topic] = "Basics",
            [QuestionColumns.Difficulty] = "Medium",
            [QuestionColumns.Marks] = "1",
            [QuestionColumns.NegativeMarks] = "0",
            [QuestionColumns.Explanation] = "Optional explanation.",
            [QuestionColumns.Tags] = "demo,sample",
        };

        switch (type)
        {
            case QuestionType.TrueFalse:
                sample[QuestionColumns.Question] = "The CPU executes instructions.";
                sample[QuestionColumns.CorrectAnswer] = "TRUE";
                break;
            case QuestionType.SingleChoice:
                sample[QuestionColumns.Question] = "Which keyword declares a constant in C#?";
                sample[QuestionColumns.OptionA] = "const";
                sample[QuestionColumns.OptionB] = "var";
                sample[QuestionColumns.OptionC] = "let";
                sample[QuestionColumns.OptionD] = "final";
                sample[QuestionColumns.CorrectOption] = "A";
                break;
            case QuestionType.MultipleChoice:
                sample[QuestionColumns.Question] = "Which of these are .NET languages?";
                sample[QuestionColumns.OptionA] = "C#";
                sample[QuestionColumns.OptionB] = "F#";
                sample[QuestionColumns.OptionC] = "Ruby";
                sample[QuestionColumns.OptionD] = "VB.NET";
                sample[QuestionColumns.CorrectOptions] = "A,B,D";
                break;
        }

        for (var i = 0; i < cols.Length; i++)
        {
            ws.Cell(2, i + 1).Value = sample.GetValueOrDefault(cols[i], string.Empty);
        }

        ws.Row(2).Style.Font.Italic = true;
        ws.Cell(2, 1).Style.Font.FontColor = XLColor.Gray;
    }

    private static void BuildInstructions(XLWorkbook wb, QuestionType type)
    {
        var ws = wb.Worksheets.Add("Instructions");
        ws.Cell(1, 1).Value = $"iExam — {TypeName(type)} question import template";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;

        var lines = new List<string>
        {
            "1. Enter one question per row on the 'Questions' sheet. The grey sample row (row 2) is an example — delete or overwrite it.",
            "2. Do not rename, reorder or remove the header columns.",
            "3. Question Code must be unique across the whole bank.",
            "4. Subject Code must match the subject this import is run against.",
            "5. Difficulty must be one of: Easy, Medium, Difficult, Expert.",
            "6. Marks must be greater than 0. Negative Marks must be 0 or greater (leave blank for 0).",
            "7. Tags are comma-separated and optional.",
        };

        switch (type)
        {
            case QuestionType.TrueFalse:
                lines.Add("8. Correct Answer must be TRUE or FALSE.");
                break;
            case QuestionType.SingleChoice:
                lines.Add("8. Provide 2–5 options (Option A–E). Option E is optional.");
                lines.Add("9. Correct Option must be a single letter (A, B, C, D or E) that matches a provided option.");
                break;
            case QuestionType.MultipleChoice:
                lines.Add("8. Provide 2–5 options (Option A–E). Option E is optional.");
                lines.Add("9. Correct Options is a comma-separated list of letters (e.g. A,C,D); at least one is required.");
                break;
        }

        lines.Add("Rows that fail validation are reported row-by-row and can be downloaded as an error report; valid rows import together.");

        for (var i = 0; i < lines.Count; i++)
        {
            ws.Cell(i + 3, 1).Value = lines[i];
        }

        ws.Column(1).Width = 120;
    }

    private static string TypeName(QuestionType type) => type switch
    {
        QuestionType.TrueFalse => "True/False",
        QuestionType.SingleChoice => "Single Correct Answer",
        QuestionType.MultipleChoice => "Multiple Correct Answers",
        _ => type.ToString()
    };
}
