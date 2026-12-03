using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Execution;
using iExam.Infrastructure.Files;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Registration.Domain;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace iExam.Modules.Registration.Application;

/// <summary>Result of issuing an admit card: its id and the signed QR token printed on it (for the scanner).</summary>
public sealed record AdmitCardIssued(Guid PublicId, string QrToken);

/// <summary>Projection of everything the admit card prints (gathered across modules by read-only SQL).</summary>
public sealed class AdmitCardData
{
    public string StudentNo { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string InstitutionName { get; set; } = "";
    public string? CampusName { get; set; }
    public string ExaminationTitle { get; set; } = "";
    public string ExaminationCode { get; set; } = "";
    public DateTimeOffset WindowOpensUtc { get; set; }
    public DateTimeOffset WindowClosesUtc { get; set; }
    public int DurationMinutes { get; set; }
}

public sealed class AdmitCardService(
    AppDbContext db, IClock clock, IAuditWriter audit, IExecutionContext execution,
    IFileStore files, QrTokenService qr)
{
    private const string Container = "admit-cards";

    public async Task<Result<AdmitCardIssued>> GenerateAsync(Guid registrationPublicId, string boardName, CancellationToken ct = default)
    {
        var reg = await db.Set<ExamRegistration>().FirstOrDefaultAsync(r => r.PublicId == registrationPublicId, ct);
        if (reg is null)
        {
            return Error.NotFound("exam_registration.not_found", "Registration not found.");
        }

        if (reg.Status != ExamRegistrationStatus.Approved)
        {
            return Error.Conflict("exam_registration.not_approved", "Admit cards are issued only for approved registrations.");
        }

        var data = await db.Database.SqlQuery<AdmitCardData>($"""
            SELECT s.StudentNo AS StudentNo, s.FullName AS StudentName,
                   i.Name AS InstitutionName, c.Name AS CampusName,
                   e.Title AS ExaminationTitle, e.Code AS ExaminationCode,
                   e.WindowOpensUtc AS WindowOpensUtc, e.WindowClosesUtc AS WindowClosesUtc,
                   pv.DurationMinutes AS DurationMinutes
            FROM reg.ExamRegistrations r
            JOIN reg.Students s ON s.Id = r.StudentId
            JOIN org.Institutions i ON i.Id = r.InstitutionId
            LEFT JOIN org.Campuses c ON c.Id = r.CampusId
            JOIN exam.Examinations e ON e.Id = r.ExaminationId
            JOIN exam.ExamPaperVersions pv ON pv.Id = e.PaperVersionId
            WHERE r.Id = {reg.Id}
            """).FirstOrDefaultAsync(ct);
        if (data is null)
        {
            return Error.Failure("admit_card.data_missing", "Could not assemble admit card data.");
        }

        var nextVersion = (await db.Set<AdmitCard>().Where(a => a.RegistrationId == reg.Id).MaxAsync(a => (int?)a.Version, ct) ?? 0) + 1;
        var token = qr.Issue(reg.Id, nextVersion);
        var qrPng = BuildQrPng(token.Token);
        var pdf = AdmitCardPdf.Build(boardName, data, qrPng);

        var stored = await files.SaveAsync(Container, pdf, "application/pdf", ct);
        var file = new FileObject
        {
            Container = stored.Container, StorageKey = stored.StorageKey, ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes, Sha256 = stored.Sha256, CreatedAtUtc = clock.UtcNow, CreatedBy = execution.ActorId
        };
        db.Add(file);
        await db.SaveChangesAsync(ct);

        var admitCard = new AdmitCard
        {
            RegistrationId = reg.Id,
            Version = nextVersion,
            PdfFileId = file.Id,
            Status = nextVersion == 1 ? AdmitCardStatus.Issued : AdmitCardStatus.Reissued,
            QrToken = new QrToken { TokenHash = token.Hash, Status = QrTokenStatus.Active, CreatedAtUtc = clock.UtcNow }
        };
        db.Add(admitCard);
        audit.Write("admit_card.generated", nameof(AdmitCard), admitCard.PublicId.ToString(), after: new { version = nextVersion });
        await db.SaveChangesAsync(ct);
        return new AdmitCardIssued(admitCard.PublicId, token.Token);
    }

    public async Task<Result<byte[]>> DownloadAsync(Guid admitCardPublicId, CancellationToken ct = default)
    {
        var card = await db.Set<AdmitCard>().FirstOrDefaultAsync(a => a.PublicId == admitCardPublicId, ct);
        if (card?.PdfFileId is null)
        {
            return Error.NotFound("admit_card.not_found", "Admit card not found.");
        }

        var file = await db.FileObjects.FirstAsync(f => f.Id == card.PdfFileId, ct);
        return await files.OpenAsync(file.Container, file.StorageKey, ct);
    }

    private static byte[] BuildQrPng(string token)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(token, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(data).GetGraphic(10);
    }
}
