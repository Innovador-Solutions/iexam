namespace iExam.Modules.Delivery.Domain;

/// <summary>
/// A candidate's examination attempt. The <see cref="DeadlineUtc"/> is fixed server-side at start and is the
/// sole authority for the timer; the client only renders a countdown toward it. A filtered unique index
/// guarantees at most one <see cref="AttemptStatus.InProgress"/> attempt per registration.
/// </summary>
public sealed class Attempt
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long RegistrationId { get; set; }
    public long CandidatePaperId { get; set; }
    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset DeadlineUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public SubmitReason? SubmitReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum AttemptStatus
{
    InProgress = 0,
    Submitted = 1,
    AutoSubmitted = 2,
    Terminated = 3,
    Scored = 4,
    Reopened = 5
}

public enum SubmitReason
{
    Candidate = 0,
    Timeout = 1,
    Disqualified = 2,
    AdministrativeClose = 3
}
