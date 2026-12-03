using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace iExam.Modules.Results.Application;

/// <summary>Renders the result-card PDF (QuestPDF, Community licence) with the required no-signature statement.</summary>
public static class ResultCardPdf
{
    private static readonly string[] OutcomeNames = ["PASS", "FAIL", "ABSENT", "DISQUALIFIED", "WITHHELD"];
    private static readonly string[] SubjectHeaders = ["Subject", "Obtained", "Max", "%", "Result"];

    public static byte[] Build(string boardName, ResultCardData d, IReadOnlyList<SubjectLine> subjects)
    {
        var outcome = d.Outcome >= 0 && d.Outcome < OutcomeNames.Length ? OutcomeNames[d.Outcome] : d.Outcome.ToString();

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(36);
                page.Size(PageSizes.A4);
                page.DefaultTextStyle(t => t.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text(boardName).Bold().FontSize(16).FontColor(Colors.Blue.Darken2);
                    col.Item().Text("Statement of Result").FontSize(12).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Medium);
                });

                page.Content().PaddingVertical(12).Column(content =>
                {
                    void Field(string label, string value) => content.Item().PaddingBottom(3).Text(txt =>
                    {
                        txt.Span($"{label}: ").SemiBold();
                        txt.Span(value);
                    });

                    Field("Student", d.StudentName);
                    Field("Student ID", d.StudentNo);
                    Field("Institution", d.InstitutionName);
                    Field("Examination", d.ExaminationTitle);
                    Field("Total marks", d.TotalMarks.ToString("0.##"));
                    Field("Marks obtained", d.Obtained.ToString("0.##"));
                    Field("Percentage", $"{d.Percent:0.##}%");
                    if (!string.IsNullOrWhiteSpace(d.Grade))
                    {
                        Field("Grade", d.Grade!);
                    }

                    content.Item().PaddingTop(4).Text(txt =>
                    {
                        txt.Span("Result: ").SemiBold();
                        txt.Span(outcome).Bold().FontColor(outcome == "PASS" ? Colors.Green.Darken2 : Colors.Red.Darken2);
                    });

                    if (subjects.Count > 0)
                    {
                        content.Item().PaddingTop(10).Text("Subject-wise marks").SemiBold();
                        content.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c => { c.RelativeColumn(2); c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
                            foreach (var h in SubjectHeaders)
                            {
                                table.Cell().Background(Colors.Grey.Lighten3).Padding(3).Text(h).SemiBold();
                            }

                            foreach (var s in subjects)
                            {
                                table.Cell().Padding(3).Text($"#{s.SubjectId}");
                                table.Cell().Padding(3).Text(s.Obtained.ToString("0.##"));
                                table.Cell().Padding(3).Text(s.Max.ToString("0.##"));
                                table.Cell().Padding(3).Text($"{s.Percent:0.##}");
                                table.Cell().Padding(3).Text(s.Passed ? "Pass" : "Fail");
                            }
                        });
                    }
                });

                page.Footer().Column(col =>
                {
                    col.Item().LineHorizontal(1).LineColor(Colors.Grey.Medium);
                    col.Item().PaddingTop(4).Text("This is a system-generated result sheet and requires no signature.")
                        .Italic().FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf();
    }
}
