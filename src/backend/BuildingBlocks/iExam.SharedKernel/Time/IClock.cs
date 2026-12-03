namespace iExam.SharedKernel.Time;

/// <summary>
/// Abstraction over the current UTC time so timer, window and deadline logic is deterministic and unit-testable.
/// Backed by <see cref="System.TimeProvider"/> in production; replaced by a fake in tests.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    private readonly TimeProvider _timeProvider = timeProvider;
    public DateTimeOffset UtcNow => _timeProvider.GetUtcNow();
}
