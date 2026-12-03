using iExam.SharedKernel.Domain;

namespace iExam.Modules.Registration.Domain;

public enum CredentialStatus { Active = 0, Expired = 1, Revoked = 2, Locked = 3 }

/// <summary>
/// A candidate's exam password for one registration. The plaintext is never stored: a keyed HMAC verifier is
/// always kept, and an AES-GCM encrypted copy is kept only until the exam window closes (so slips/resends
/// don't need regeneration — docs/00 R-12). After close, <see cref="SecretEnc"/> is cleared.
/// </summary>
public sealed class ExamCredential : AggregateRoot, IAuditable
{
    public long RegistrationId { get; set; }
    public byte[] SecretHmac { get; set; } = [];
    public byte[]? SecretEnc { get; set; }
    public int KeyVersion { get; set; }
    public DateTimeOffset IssuedAtUtc { get; set; }
    public DateTimeOffset ExpiresUtc { get; set; }
    public CredentialStatus Status { get; set; } = CredentialStatus.Active;
    public int FailedAttempts { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

public enum AdmitCardStatus { Draft = 0, Issued = 1, Reissued = 2, Revoked = 3 }
public enum QrTokenStatus { Active = 0, Revoked = 1 }

/// <summary>A generated admit card (PDF) for a registration, carrying a signed QR token for attendance.</summary>
public sealed class AdmitCard : AggregateRoot, IAuditable
{
    public long RegistrationId { get; set; }
    public int Version { get; set; } = 1;
    public long? PdfFileId { get; set; }
    public AdmitCardStatus Status { get; set; } = AdmitCardStatus.Issued;
    public QrToken? QrToken { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

/// <summary>
/// The signed attendance token embedded in an admit card's QR. The QR carries the opaque signed string; only
/// its hash is stored, and it resolves to the registration through a server-side verification (no PII in the QR).
/// </summary>
public sealed class QrToken : Entity
{
    public long AdmitCardId { get; set; }
    public byte[] TokenHash { get; set; } = [];
    public QrTokenStatus Status { get; set; } = QrTokenStatus.Active;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public enum AttendanceStatus { NotMarked = 0, Present = 1, Absent = 2, Disqualified = 3 }
public enum AttendanceMethod { Qr = 0, Manual = 1 }

/// <summary>A candidate's attendance for an examination (PK on registration → duplicate attendance impossible).</summary>
public sealed class Attendance : IAuditable
{
    public long RegistrationId { get; set; }
    public long ExamVenueId { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.NotMarked;
    public DateTimeOffset? MarkedAtUtc { get; set; }
    public long? MarkedBy { get; set; }
    public AttendanceMethod Method { get; set; }
    public string? Reason { get; set; }
    public string? DeviceId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

/// <summary>Append-only log of attendance state changes (QR scan, manual override) for audit.</summary>
public sealed class AttendanceEvent : Entity
{
    public long RegistrationId { get; set; }
    public AttendanceStatus Status { get; set; }
    public AttendanceMethod Method { get; set; }
    public long? ByUserId { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset AtUtc { get; set; }
}
