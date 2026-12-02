using iExam.Infrastructure.Files;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Results.Domain;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Results.Application;

public sealed class ResultCardData
{
    public long ResultId { get; set; }
    public Guid ResultPublicId { get; set; }
    public string StudentNo { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string InstitutionName { get; set; } = "";
    public string ExaminationTitle { get; set; } = "";
    [Precision(9, 2)] public decimal TotalMarks { get; set; }
    [Precision(9, 2)] public decimal Obtained { get; set; }
    [Precision(5, 2)] public decimal Percent { get; set; }
    public int Outcome { get; set; }
    public string? Grade { get; set; }
    public string? Email { get; set; }
    public string? Mobile { get; set; }
}

public sealed record GeneratedCard(Guid ResultPublicId, int Outcome, string? Email, string? Mobile);

/// <summary>
/// Generates and stores result-card PDFs for released results that don't have one yet (async, Worker-driven —
/// docs/06 §6). Returns the contacts so the caller can queue notifications. Stored permanently in blob storage
/// and linked to the result.
/// </summary>
public sealed class ResultCardService(AppDbContext db, IClock clock, IFileStore files)
{
    private const string Container = "result-cards";
    private const string BoardName = "Board of Examination";

    public async Task<IReadOnlyList<GeneratedCard>> GeneratePendingAsync(int batchSize = 100, CancellationToken ct = default)
    {
        var rows = await db.Database.SqlQuery<ResultCardData>($"""
            SELECT TOP ({batchSize})
                   r.Id AS ResultId, r.PublicId AS ResultPublicId, s.StudentNo AS StudentNo, s.FullName AS StudentName,
                   i.Name AS InstitutionName, e.Title AS ExaminationTitle, r.TotalMarks AS TotalMarks,
                   r.Obtained AS Obtained, r.[Percent] AS [Percent], r.Outcome AS Outcome, r.Grade AS Grade,
                   s.Email AS Email, s.Mobile AS Mobile
            FROM res.Results r
            JOIN reg.Students s ON s.Id = r.StudentId
            JOIN org.Institutions i ON i.Id = r.InstitutionId
            JOIN exam.Examinations e ON e.Id = r.ExaminationId
            WHERE r.IsCurrent = 1 AND r.ReleaseStatus = 1
              AND NOT EXISTS (SELECT 1 FROM res.ResultCards c WHERE c.ResultId = r.Id AND c.Revision = r.Revision)
            ORDER BY r.Id
            """).ToListAsync(ct);

        var generated = new List<GeneratedCard>();
        foreach (var data in rows)
        {
            var subjects = await db.Database.SqlQuery<SubjectLine>($"""
                SELECT sr.SubjectId AS SubjectId, sr.Obtained AS Obtained, sr.Max AS Max, sr.[Percent] AS [Percent], sr.Passed AS Passed
                FROM res.SubjectResults sr WHERE sr.ResultId = {data.ResultId} ORDER BY sr.SubjectId
                """).ToListAsync(ct);

            var pdf = ResultCardPdf.Build(BoardName, data, subjects);
            var stored = await files.SaveAsync(Container, pdf, "application/pdf", ct);
            var file = new FileObject
            {
                Container = stored.Container, StorageKey = stored.StorageKey, ContentType = stored.ContentType,
                SizeBytes = stored.SizeBytes, Sha256 = stored.Sha256, CreatedAtUtc = clock.UtcNow
            };
            db.Add(file);
            await db.SaveChangesAsync(ct);

            db.Add(new ResultCard { ResultId = data.ResultId, Revision = 1, PdfFileId = file.Id, GeneratedAtUtc = clock.UtcNow });
            await db.SaveChangesAsync(ct);

            generated.Add(new GeneratedCard(data.ResultPublicId, data.Outcome, data.Email, data.Mobile));
        }

        return generated;
    }
}

public sealed class SubjectLine
{
    public long SubjectId { get; set; }
    [Precision(9, 2)] public decimal Obtained { get; set; }
    [Precision(9, 2)] public decimal Max { get; set; }
    [Precision(5, 2)] public decimal Percent { get; set; }
    public bool Passed { get; set; }
}
