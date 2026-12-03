namespace iExam.Infrastructure.Execution;

/// <summary>
/// Ambient facts about who is making the current request, used to stamp provenance and audit rows.
/// Populated per request from the authenticated principal (or a background-job identity).
/// </summary>
public interface IExecutionContext
{
    long? ActorId { get; }
    ActorType ActorType { get; }
    string? ActorRole { get; }
    long? InstitutionId { get; }
    string? IpAddress { get; }
    string? UserAgent { get; }
    string CorrelationId { get; }
}

public enum ActorType
{
    System = 0,
    Staff = 1,
    Student = 2,
    Candidate = 3,
    Platform = 4
}

/// <summary>Default context for background jobs / startup with no HTTP principal.</summary>
public sealed class SystemExecutionContext : IExecutionContext
{
    public long? ActorId => null;
    public ActorType ActorType => ActorType.System;
    public string? ActorRole => "system";
    public long? InstitutionId => null;
    public string? IpAddress => null;
    public string? UserAgent => null;
    public string CorrelationId { get; } = Guid.CreateVersion7().ToString("n");
}
