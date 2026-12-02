using ClosedXML.Excel;

namespace iExam.Modules.QuestionBank.Excel;

/// <summary>One parsed spreadsheet row: its 1-based worksheet row number and header→value cells.</summary>
public sealed record ParsedRow(int RowNumber, IReadOnlyDictionary<string, string?> Cells)
{
    public string? Get(string column) => Cells.TryGetValue(column, out var v) ? v : null;
}

public static class QuestionImportParser
{
    public const string DataSheet = "Questions";

    /// <summary>Parses the Questions sheet into rows. Throws <see cref="ImportParseException"/> on a bad file.</summary>
    public static IReadOnlyList<ParsedRow> Parse(byte[] content)
    {
        XLWorkbook wb;
        try
        {
            wb = new XLWorkbook(new MemoryStream(content));
        }
        catch (Exception ex)
        {
            throw new ImportParseException("The file could not be read as an Excel workbook.", ex);
        }

        using (wb)
        {
            var ws = wb.Worksheets.FirstOrDefault(w => w.Name == DataSheet) ?? wb.Worksheets.FirstOrDefault()
                ?? throw new ImportParseException("The workbook has no worksheets.");

            var headerRow = ws.FirstRowUsed() ?? throw new ImportParseException("The sheet is empty.");
            var headers = headerRow.CellsUsed().ToDictionary(c => c.Address.ColumnNumber, c => c.GetString().Trim());

            var rows = new List<ParsedRow>();
            foreach (var row in ws.RowsUsed().Skip(1))
            {
                var cells = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                var anyValue = false;
                foreach (var (colNum, name) in headers)
                {
                    var value = row.Cell(colNum).GetString().Trim();
                    cells[name] = value.Length == 0 ? null : value;
                    anyValue |= value.Length > 0;
                }

                if (anyValue)
                {
                    rows.Add(new ParsedRow(row.RowNumber(), cells));
                }
            }

            return rows;
        }
    }
}

public sealed class ImportParseException(string message, Exception? inner = null) : Exception(message, inner);
