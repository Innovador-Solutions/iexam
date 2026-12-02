using iExam.SharedKernel.Domain;

namespace iExam.Modules.Registration.Domain;

/// <summary>
/// A student's admission to a course at an institution (the "enrollment" registration, distinct from exam
/// registration). Reflected in the Board database and dashboards once Approved/Active. Cannot be approved
/// until the student's Matriculation documents are manually verified.
/// </summary>
public sealed class CourseEnrollment : AggregateRoot, IAuditable, ICampusOwned
{
    public long StudentId { get; set; }
    public long InstitutionId { get; set; }
    public long CampusId { get; set; }
    public long CourseVersionId { get; set; }

    /// <summary>Board-generated, immutable enrollment number.</summary>
    public required string EnrollmentNo { get; set; }
    public DateOnly EnrollmentDate { get; set; }
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Draft;

    public ICollection<EnrollmentDocument> Documents { get; set; } = [];

    long ICampusOwned.CampusId => CampusId;

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

public enum EnrollmentStatus
{
    Draft = 0,
    DocsPending = 1,
    UnderVerification = 2,
    Verified = 3,
    Submitted = 4,
    Approved = 5,
    Active = 6,
    Completed = 7,
    Rejected = 8,
    Cancelled = 9,
    Withdrawn = 10
}

/// <summary>An uploaded Matriculation document (marksheet or pass certificate) attached to an enrollment.</summary>
public sealed class EnrollmentDocument : Entity, IAuditable
{
    public long EnrollmentId { get; set; }
    public MatricDocType DocType { get; set; }
    public long FileObjectId { get; set; }
    public OcrStatus OcrStatus { get; set; } = OcrStatus.Pending;
    public ArchiveStatus ArchiveStatus { get; set; } = ArchiveStatus.Live;
    public long? UploadedBy { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; }

    public DocumentExtraction? Extraction { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    long? IAuditable.CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

public enum MatricDocType { Marksheet = 0, PassCertificate = 1 }
public enum OcrStatus { Pending = 0, Done = 1, Failed = 2 }
public enum ArchiveStatus { Live = 0, Archived = 1 }

/// <summary>The OCR output for a document: extracted fields (with confidence) and raw text, provider-tagged.</summary>
public sealed class DocumentExtraction : Entity
{
    public long DocumentId { get; set; }
    public required string Provider { get; set; }
    public string? ModelVersion { get; set; }

    /// <summary>JSON array of { name, value, confidence } extracted fields.</summary>
    public required string FieldsJson { get; set; }
    public string? RawText { get; set; }
    public decimal MinConfidence { get; set; }
    public DateTimeOffset ExtractedAtUtc { get; set; }
}

/// <summary>The Factotum's manual verification/approval of an enrollment's documents (1:1 with enrollment).</summary>
public sealed class DocumentVerification : Entity, IAuditable
{
    public long EnrollmentId { get; set; }
    public long VerifiedByUserId { get; set; }
    public DateTimeOffset VerifiedAtUtc { get; set; }
    public string? DiscrepancyNotes { get; set; }
    public bool Approved { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    long? IAuditable.CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}
