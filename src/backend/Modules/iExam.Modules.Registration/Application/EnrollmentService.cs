using System.Globalization;
using System.Text.Json;
using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Execution;
using iExam.Infrastructure.Files;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Registration.Documents;
using iExam.Modules.Registration.Domain;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Registration.Application;

/// <summary>
/// Course-enrollment workflow: create → upload Matric documents (+OCR) → manual Factotum verification &
/// approval (OCR is advisory only) → submit → approve. Enforces that both documents are uploaded and OCR'd
/// before verification, and that enrollment cannot be approved until the academic record is verified.
/// </summary>
public sealed class EnrollmentService(
    AppDbContext db, IClock clock, IAuditWriter audit, IFileStore files,
    IDocumentExtractor extractor, IExecutionContext execution)
{
    private const string DocContainer = "matric-documents";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<Guid>> CreateAsync(Guid studentPublicId, long courseVersionId, CancellationToken ct = default)
    {
        var student = await db.Set<Student>().FirstOrDefaultAsync(s => s.PublicId == studentPublicId, ct);
        if (student is null)
        {
            return Error.NotFound("student.not_found", "Student not found.");
        }

        var enrollment = new CourseEnrollment
        {
            StudentId = student.Id,
            InstitutionId = student.InstitutionId,
            CampusId = student.CampusId,
            CourseVersionId = courseVersionId,
            EnrollmentNo = $"ENR-{clock.UtcNow:yy}-{Guid.CreateVersion7().ToString("n")[..10].ToUpperInvariant()}",
            EnrollmentDate = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime),
            Status = EnrollmentStatus.DocsPending
        };
        db.Add(enrollment);

        if (!await db.Set<AcademicMasterRecord>().AnyAsync(a => a.StudentId == student.Id, ct))
        {
            db.Add(new AcademicMasterRecord
            {
                StudentId = student.Id,
                InstitutionId = student.InstitutionId,
                VerificationStatus = VerificationStatus.Pending
            });
        }

        audit.Write("enrollment.created", nameof(CourseEnrollment), enrollment.PublicId.ToString(),
            after: new { enrollment.EnrollmentNo, enrollment.CourseVersionId });
        await db.SaveChangesAsync(ct);
        return enrollment.PublicId;
    }

    public async Task<Result<DocumentExtractionResult>> UploadDocumentAsync(
        Guid enrollmentPublicId, MatricDocType docType, byte[] content, string contentType, CancellationToken ct = default)
    {
        var enrollment = await db.Set<CourseEnrollment>()
            .Include(e => e.Documents)
            .FirstOrDefaultAsync(e => e.PublicId == enrollmentPublicId, ct);
        if (enrollment is null)
        {
            return Error.NotFound("enrollment.not_found", "Enrollment not found.");
        }

        if (enrollment.Status is EnrollmentStatus.Approved or EnrollmentStatus.Active or EnrollmentStatus.Completed)
        {
            return Error.Conflict("enrollment.locked", "Documents cannot be changed after approval.");
        }

        var stored = await files.SaveAsync(DocContainer, content, contentType, ct);
        var fileObject = new FileObject
        {
            Container = stored.Container,
            StorageKey = stored.StorageKey,
            ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes,
            Sha256 = stored.Sha256,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = execution.ActorId
        };
        db.Add(fileObject);
        await db.SaveChangesAsync(ct);

        var extraction = await extractor.ExtractAsync(content, contentType, docType, ct);

        var existing = enrollment.Documents.FirstOrDefault(d => d.DocType == docType);
        if (existing is not null)
        {
            db.Remove(existing); // re-upload replaces the prior document + extraction
        }

        var document = new EnrollmentDocument
        {
            EnrollmentId = enrollment.Id,
            DocType = docType,
            FileObjectId = fileObject.Id,
            OcrStatus = OcrStatus.Done,
            UploadedBy = execution.ActorId,
            UploadedAtUtc = clock.UtcNow,
            Extraction = new DocumentExtraction
            {
                Provider = extraction.Provider,
                ModelVersion = extraction.ModelVersion,
                FieldsJson = JsonSerializer.Serialize(extraction.Fields, Json),
                RawText = extraction.RawText,
                MinConfidence = extraction.MinConfidence,
                ExtractedAtUtc = clock.UtcNow
            }
        };
        db.Add(document);

        // Advance to UnderVerification once both documents are present and OCR'd.
        var haveMarksheet = docType == MatricDocType.Marksheet
            || enrollment.Documents.Any(d => d.DocType == MatricDocType.Marksheet);
        var haveCertificate = docType == MatricDocType.PassCertificate
            || enrollment.Documents.Any(d => d.DocType == MatricDocType.PassCertificate);
        if (haveMarksheet && haveCertificate)
        {
            enrollment.Status = EnrollmentStatus.UnderVerification;
        }

        audit.Write("enrollment.document_uploaded", nameof(EnrollmentDocument), enrollment.PublicId.ToString(),
            after: new { docType, extraction.Provider, extraction.MinConfidence });
        await db.SaveChangesAsync(ct);
        return extraction;
    }

    public async Task<Result> VerifyAndApproveAsync(
        Guid enrollmentPublicId, IReadOnlyDictionary<string, string?> correctedFields,
        string? discrepancyNotes, CancellationToken ct = default)
    {
        var enrollment = await db.Set<CourseEnrollment>()
            .Include(e => e.Documents).ThenInclude(d => d.Extraction)
            .FirstOrDefaultAsync(e => e.PublicId == enrollmentPublicId, ct);
        if (enrollment is null)
        {
            return Error.NotFound("enrollment.not_found", "Enrollment not found.");
        }

        var hasBoth = enrollment.Documents.Any(d => d.DocType == MatricDocType.Marksheet && d.OcrStatus == OcrStatus.Done)
            && enrollment.Documents.Any(d => d.DocType == MatricDocType.PassCertificate && d.OcrStatus == OcrStatus.Done);
        if (!hasBoth)
        {
            return Error.Validation("enrollment.docs_incomplete",
                "Both the Matriculation marksheet and pass certificate must be uploaded and OCR-processed before verification.");
        }

        var master = await db.Set<AcademicMasterRecord>().FirstOrDefaultAsync(a => a.StudentId == enrollment.StudentId, ct);
        if (master is null)
        {
            return Error.Failure("academic.master_missing", "Academic master record missing.");
        }

        // Resolve final field values: OCR extraction overlaid with the Factotum's corrections.
        var resolved = ResolveFields(enrollment, correctedFields);
        var before = new { master.MatricExamDate, master.MatricRollNo, master.VerificationStatus };

        master.MatricExamDate = ParseDate(resolved.GetValueOrDefault(MatricFields.ExamDate));
        master.MatricRollNo = resolved.GetValueOrDefault(MatricFields.RollNo);
        master.MatricBoardName = resolved.GetValueOrDefault(MatricFields.BoardName);
        master.MatricPassingYear = ParseInt(resolved.GetValueOrDefault(MatricFields.PassingYear));
        master.MatricTotalMarks = ParseDecimal(resolved.GetValueOrDefault(MatricFields.TotalMarks));
        master.MatricObtainedMarks = ParseDecimal(resolved.GetValueOrDefault(MatricFields.ObtainedMarks));
        master.MatricGrade = resolved.GetValueOrDefault(MatricFields.Grade);

        if (master.MatricExamDate is null)
        {
            return Error.Validation("academic.exam_date_required",
                "A valid Matriculation Examination Date is required to verify the record.");
        }

        master.VerificationStatus = VerificationStatus.Verified;
        master.VerifiedByUserId = execution.ActorId;
        master.VerifiedAtUtc = clock.UtcNow;

        db.Add(new DocumentVerification
        {
            EnrollmentId = enrollment.Id,
            VerifiedByUserId = execution.ActorId ?? 0,
            VerifiedAtUtc = clock.UtcNow,
            DiscrepancyNotes = discrepancyNotes,
            Approved = true
        });

        // Archive the original documents.
        foreach (var doc in enrollment.Documents)
        {
            var fo = await db.FileObjects.FirstOrDefaultAsync(f => f.Id == doc.FileObjectId, ct);
            if (fo is not null)
            {
                await files.ArchiveAsync(fo.Container, fo.StorageKey, ct);
                fo.Archived = true;
                doc.ArchiveStatus = ArchiveStatus.Archived;
            }
        }

        enrollment.Status = EnrollmentStatus.Verified;

        // The corrections themselves are audited (before/after) so OCR overrides are traceable.
        audit.Write("academic.master_verified", nameof(AcademicMasterRecord), master.PublicId.ToString(),
            before: before,
            after: new { master.MatricExamDate, master.MatricRollNo, master.VerificationStatus, corrections = correctedFields },
            reason: discrepancyNotes);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> SubmitAsync(Guid enrollmentPublicId, CancellationToken ct = default)
        => await TransitionAsync(enrollmentPublicId, EnrollmentStatus.Verified, EnrollmentStatus.Submitted, "enrollment.submitted", ct);

    public async Task<Result> ApproveAsync(Guid enrollmentPublicId, CancellationToken ct = default)
        => await TransitionAsync(enrollmentPublicId, EnrollmentStatus.Submitted, EnrollmentStatus.Active, "enrollment.approved", ct);

    private async Task<Result> TransitionAsync(
        Guid enrollmentPublicId, EnrollmentStatus from, EnrollmentStatus to, string action, CancellationToken ct)
    {
        var enrollment = await db.Set<CourseEnrollment>().FirstOrDefaultAsync(e => e.PublicId == enrollmentPublicId, ct);
        if (enrollment is null)
        {
            return Error.NotFound("enrollment.not_found", "Enrollment not found.");
        }

        if (enrollment.Status != from)
        {
            return Error.Conflict("enrollment.invalid_state",
                $"Enrollment must be {from} to perform this action (currently {enrollment.Status}).");
        }

        enrollment.Status = to;
        audit.Write(action, nameof(CourseEnrollment), enrollment.PublicId.ToString(), after: new { to });
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static Dictionary<string, string?> ResolveFields(
        CourseEnrollment enrollment, IReadOnlyDictionary<string, string?> corrections)
    {
        var resolved = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        // Prefer the marksheet's extracted values, then the certificate's.
        foreach (var doc in enrollment.Documents.OrderBy(d => d.DocType))
        {
            if (doc.Extraction is null)
            {
                continue;
            }

            var fields = JsonSerializer.Deserialize<List<ExtractedField>>(doc.Extraction.FieldsJson, Json) ?? [];
            foreach (var f in fields)
            {
                resolved.TryAdd(f.Name, f.Value);
            }
        }

        foreach (var (key, value) in corrections)
        {
            resolved[key] = value;    // Factotum corrections win
        }

        return resolved;
    }

    private static DateOnly? ParseDate(string? s)
        => DateOnly.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    private static int? ParseInt(string? s)
        => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : null;
    private static decimal? ParseDecimal(string? s)
        => decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;
}
