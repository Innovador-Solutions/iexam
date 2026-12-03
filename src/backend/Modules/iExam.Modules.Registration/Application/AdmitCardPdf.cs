using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace iExam.Modules.Registration.Application;

/// <summary>Renders the admit-card PDF with QuestPDF (Community licence).</summary>
public static class AdmitCardPdf
{
    public static byte[] Build(string boardName, AdmitCardData d, byte[] qrPng)
    {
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
                    col.Item().Text("Examination Admit Card").FontSize(12).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Medium);
                });

                page.Content().PaddingVertical(12).Column(content =>
                {
                    content.Item().Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            void Field(string label, string value) => col.Item().PaddingBottom(4).Text(txt =>
                            {
                                txt.Span($"{label}: ").SemiBold();
                                txt.Span(value);
                            });

                            Field("Student", d.StudentName);
                            Field("Student ID", d.StudentNo);
                            Field("Institution", d.InstitutionName);
                            if (!string.IsNullOrWhiteSpace(d.CampusName))
                            {
                                Field("Campus", d.CampusName!);
                            }

                            Field("Examination", $"{d.ExaminationTitle} ({d.ExaminationCode})");
                            Field("Window opens", d.WindowOpensUtc.ToString("u"));
                            Field("Window closes", d.WindowClosesUtc.ToString("u"));
                            Field("Duration", $"{d.DurationMinutes} minutes");
                        });

                        row.ConstantItem(140).Column(col =>
                        {
                            col.Item().AlignRight().Width(120).Image(qrPng);
                            col.Item().AlignRight().Width(120).Text("Scan at the exam centre").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });
                    });

                    content.Item().PaddingTop(10).Text("Instructions").SemiBold();
                    content.Item().Text("• Bring this admit card and your CNIC/B-Form to the examination centre.");
                    content.Item().Text("• You must be scanned and marked PRESENT before you can start.");
                    content.Item().Text("• Your examination duration begins when you click Start Exam after the rules screen.");
                    content.Item().Text("• Do not power off or close the browser during the examination.");
                });

                page.Footer().Column(col =>
                {
                    col.Item().LineHorizontal(1).LineColor(Colors.Grey.Medium);
                    col.Item().PaddingTop(4).Text("This is a system-generated admit card and requires no signature.")
                        .Italic().FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf();
    }
}
