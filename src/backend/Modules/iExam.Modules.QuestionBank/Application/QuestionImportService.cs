using ClosedXML.Excel;
using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Execution;
using iExam.Infrastructure.Files;
using iExam.Infrastructure.Persistence;
using iExam.Modules.QuestionBank.Domain;
using iExam.Modules.QuestionBank.Excel;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.QuestionBank.Application;

public sealed record ImportPreview(
    Guid JobPublicId, int TotalRows, int ValidRows, int ErrorRows, IReadOnlyList<RowError> Errors);

/// <summary>
/// Excel question-bank import: validate+preview, then transactional commit of the valid rows. Invalid rows
/// never import; they are reported per-row and downloadable as an error report (brief §13).
/// </summary>
public sealed class QuestionImportService(
    AppDbContext db, IClock clock, IAuditWriter audit, IExecutionContext execution, IFileStore files)
{
    private const string Container = "question-imports";

    public async Task<Result<ImportPreview>> PreviewAsync(
        long subjectId, string subjectCode, QuestionType type, byte[] content, CancellationToken ct = default)
    {
        IReadOnlyList<ParsedRow> rows;
        try
        {
            rows = QuestionImportParser.Parse(content);
        }
        catch (ImportParseException ex)
        {
            return Error.Validation("import.unreadable", ex.Message);
        }

        var (valid, errors) = await ValidateAllAsync(rows, type, subjectCode, ct);

        var stored = await files.SaveAsync(Container, content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ct);
        var fileObject = new FileObject
        {
            Container = stored.Container, StorageKey = stored.StorageKey, ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes, Sha256 = stored.Sha256, CreatedAtUtc = clock.UtcNow, CreatedBy = execution.ActorId
        };
        db.Add(fileObject);
        await db.SaveChangesAsync(ct);

        var job = new ImportJob
        {
            SubjectId = subjectId,
            QuestionType = type,
            Status = ImportStatus.Previewed,
            TotalRows = rows.Count,
            ValidRows = valid.Count,
            ErrorRows = rows.Count - valid.Count,
            FileObjectId = fileObject.Id,
            CreatedAtUtc = clock.UtcNow
        };
        foreach (var e in errors)
        {
            job.Errors.Add(new ImportRowError { RowNumber = e.RowNumber, Column = e.Column, Message = e.Message, RawValue = e.RawValue });
        }

        db.Add(job);
        audit.Write("question_import.previewed", nameof(ImportJob), job.PublicId.ToString(),
            after: new { job.TotalRows, job.ValidRows, job.ErrorRows });
        await db.SaveChangesAsync(ct);

        return new ImportPreview(job.PublicId, job.TotalRows, job.ValidRows, job.ErrorRows, errors);
    }

    public async Task<Result<int>> CommitAsync(Guid jobPublicId, CancellationToken ct = default)
    {
        var job = await db.Set<ImportJob>().FirstOrDefaultAsync(j => j.PublicId == jobPublicId, ct);
        if (job is null)
        {
            return Error.NotFound("import.not_found", "Import job not found.");
        }

        if (job.Status == ImportStatus.Committed)
        {
            return Error.Conflict("import.already_committed", "This import has already been committed.");
        }

        if (job.FileObjectId is null)
        {
            return Error.Failure("import.file_missing", "The import file is no longer available.");
        }

        var fo = await db.FileObjects.FirstAsync(f => f.Id == job.FileObjectId, ct);
        var content = await files.OpenAsync(fo.Container, fo.StorageKey, ct);

        var subject = await ResolveSubjectCodeAsync(job.SubjectId, ct);
        var rows = QuestionImportParser.Parse(content);
        var (valid, _) = await ValidateAllAsync(rows, job.QuestionType, subject, ct);

        foreach (var (code, draft) in valid)
        {
            var question = new Question { Code = code, SubjectId = job.SubjectId, Status = QuestionStatus.Draft };
            var version = QuestionService.BuildVersion(draft, QuestionContent.ComputeHash(draft), 1);
            question.Versions.Add(version);
            db.Add(question);
        }

        await db.SaveChangesAsync(ct);

        // Link current version pointers (ids now assigned).
        job.Status = ImportStatus.Committed;
        job.ImportedRows = valid.Count;
        audit.Write("question_import.committed", nameof(ImportJob), job.PublicId.ToString(),
            after: new { imported = valid.Count });
        await db.SaveChangesAsync(ct);
        return valid.Count;
    }

    public async Task<Result<byte[]>> BuildErrorReportAsync(Guid jobPublicId, CancellationToken ct = default)
    {
        var job = await db.Set<ImportJob>().Include(j => j.Errors).FirstOrDefaultAsync(j => j.PublicId == jobPublicId, ct);
        if (job is null)
        {
            return Error.NotFound("import.not_found", "Import job not found.");
        }

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Errors");
        ws.Cell(1, 1).Value = "Row";
        ws.Cell(1, 2).Value = "Column";
        ws.Cell(1, 3).Value = "Message";
        ws.Cell(1, 4).Value = "Value";
        ws.Range(1, 1, 1, 4).Style.Font.Bold = true;

        var r = 2;
        foreach (var e in job.Errors.OrderBy(e => e.RowNumber).ThenBy(e => e.Column))
        {
            ws.Cell(r, 1).Value = e.RowNumber;
            ws.Cell(r, 2).Value = e.Column ?? string.Empty;
            ws.Cell(r, 3).Value = e.Message;
            ws.Cell(r, 4).Value = e.RawValue ?? string.Empty;
            r++;
        }

        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>Validates all rows + applies within-file and against-bank uniqueness. Shared by preview and commit.</summary>
    private async Task<(List<(string Code, QuestionDraft Draft)> Valid, List<RowError> Errors)> ValidateAllAsync(
        IReadOnlyList<ParsedRow> rows, QuestionType type, string subjectCode, CancellationToken ct)
    {
        var errors = new List<RowError>();
        var candidates = new List<(int Row, string Code, QuestionDraft Draft, string HashHex)>();

        foreach (var row in rows)
        {
            var v = QuestionRowValidator.Validate(row, type, subjectCode);
            if (!v.IsValid)
            {
                errors.AddRange(v.Errors);
                continue;
            }

            var hashHex = Convert.ToHexStringLower(QuestionContent.ComputeHash(v.Draft!));
            candidates.Add((row.RowNumber, v.Code!, v.Draft!, hashHex));
        }

        // Within-file duplicate codes / content.
        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenHashes = new HashSet<string>(StringComparer.Ordinal);
        var bannedRows = new HashSet<int>();

        foreach (var c in candidates)
        {
            if (!seenCodes.Add(c.Code))
            {
                errors.Add(new RowError(c.Row, QuestionColumns.QuestionCode, "Duplicate Question Code within the file.", c.Code));
                bannedRows.Add(c.Row);
            }

            if (!seenHashes.Add(c.HashHex))
            {
                errors.Add(new RowError(c.Row, null, "Duplicate question content within the file.", null));
                bannedRows.Add(c.Row);
            }
        }

        // Codes already present in the bank.
        var codes = candidates.Select(c => c.Code).ToList();
        var existing = await db.Set<Question>().IgnoreQueryFilters()
            .Where(q => codes.Contains(q.Code)).Select(q => q.Code).ToListAsync(ct);
        var existingSet = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var valid = new List<(string, QuestionDraft)>();
        foreach (var c in candidates)
        {
            if (existingSet.Contains(c.Code))
            {
                errors.Add(new RowError(c.Row, QuestionColumns.QuestionCode, "Question Code already exists in the bank.", c.Code));
                bannedRows.Add(c.Row);
            }

            if (!bannedRows.Contains(c.Row))
            {
                valid.Add((c.Code, c.Draft));
            }
        }

        return (valid, errors);
    }

    private async Task<string> ResolveSubjectCodeAsync(long subjectId, CancellationToken ct)
    {
        // Subject code is read via raw SQL to avoid a cross-module entity reference.
        var code = await db.Database.SqlQuery<string>(
            $"SELECT Code AS Value FROM acad.Subjects WHERE Id = {subjectId}").FirstOrDefaultAsync(ct);
        return code ?? string.Empty;
    }
}
