using iExam.SharedKernel.Domain;

namespace iExam.Modules.Registration.Domain;

/// <summary>
/// A student (examination candidate), owned by an institution/campus. CNIC/B-Form is stored as a keyed hash
/// (unique Board-wide, for duplicate detection) plus an encrypted value; the plaintext is never stored.
/// </summary>
public sealed class Student : AggregateRoot, IAuditable, ICampusOwned, ISoftDeletable
{
    public long InstitutionId { get; set; }
    public long CampusId { get; set; }

    /// <summary>Board-generated, immutable student id (e.g. BOE-26-000123).</summary>
    public required string StudentNo { get; set; }

    public required string FullName { get; set; }
    public string? FatherName { get; set; }
    public string? MotherName { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Gender? Gender { get; set; }

    /// <summary>Keyed HMAC of CNIC/B-Form — unique Board-wide. Null until captured.</summary>
    public byte[]? NationalIdHash { get; set; }
    /// <summary>AES-GCM encrypted CNIC/B-Form.</summary>
    public byte[]? NationalIdEnc { get; set; }

    public string? Email { get; set; }
    public string? Mobile { get; set; }
    public string? Address { get; set; }
    public long? PhotoFileId { get; set; }
    public StudentStatus Status { get; set; } = StudentStatus.Active;

    long ICampusOwned.CampusId => CampusId;

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}

public enum Gender { Male = 0, Female = 1, Other = 2 }
public enum StudentStatus { Active = 0, Inactive = 1, Blocked = 2 }

/// <summary>
/// Verified pre-admission academic record. The Matriculation Examination Date is the anchor for the
/// 35.7-month final-year eligibility rule. Values become authoritative only after manual Factotum approval.
/// </summary>
public sealed class AcademicMasterRecord : AggregateRoot, IAuditable, ITenantOwned
{
    public long StudentId { get; set; }
    public long InstitutionId { get; set; }

    public DateOnly? MatricExamDate { get; set; }
    public string? MatricRollNo { get; set; }
    public string? MatricBoardName { get; set; }
    public int? MatricPassingYear { get; set; }
    public decimal? MatricTotalMarks { get; set; }
    public decimal? MatricObtainedMarks { get; set; }
    public string? MatricGrade { get; set; }

    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Pending;
    public long? VerifiedByUserId { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

public enum VerificationStatus { Pending = 0, Verified = 1, Rejected = 2 }
