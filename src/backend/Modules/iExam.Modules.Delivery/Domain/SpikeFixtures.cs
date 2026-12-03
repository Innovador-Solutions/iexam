namespace iExam.Modules.Delivery.Domain;

// ---------------------------------------------------------------------------------------------------------
// Phase-2 LOAD-SPIKE stand-ins. These minimal tables let the exam-delivery hot path (login → start →
// autosave → submit → score) be built and load-tested now, before the full Examinations/Registration
// modules exist. Phases 5–7 replace LoadExam/LoadCandidate with real Examination + ExamRegistration +
// ExamCredential references; Attempt/CandidatePaper/CandidateAnswer are the real delivery tables and stay.
// ---------------------------------------------------------------------------------------------------------

/// <summary>Stand-in for a scheduled examination window during the spike.</summary>
public sealed class LoadExam
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public required string Title { get; set; }
    public int DurationMinutes { get; set; }
    public DateTimeOffset WindowOpensUtc { get; set; }
    public DateTimeOffset LastStartUtc { get; set; }
    public DateTimeOffset WindowClosesUtc { get; set; }
    public int TotalQuestions { get; set; }
    public decimal TotalMarks { get; set; }
    public decimal PassPercent { get; set; }
    public int GraceSeconds { get; set; } = 5;
}

/// <summary>Stand-in for an approved registration + exam credential during the spike.</summary>
public sealed class LoadCandidate
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long ExamId { get; set; }
    public required string EnrollmentNo { get; set; }
    public byte[] Cnic { get; set; } = [];

    /// <summary>HMAC-SHA256(password) with a Key Vault pepper. The plaintext password is never stored.</summary>
    public byte[] PasswordHmac { get; set; } = [];
    public int KeyVersion { get; set; } = 1;
}

/// <summary>Scored outcome of an attempt (spike-local; Phases 8 moves this to the Results module).</summary>
public sealed class AttemptScore
{
    public long AttemptId { get; set; }
    public decimal TotalMarks { get; set; }
    public decimal Obtained { get; set; }
    public decimal Percent { get; set; }
    public ResultOutcome Outcome { get; set; }
    public DateTimeOffset ScoredAtUtc { get; set; }
}

public enum ResultOutcome
{
    Pass = 0,
    Fail = 1,
    Absent = 2,
    Disqualified = 3,
    Withheld = 4
}
