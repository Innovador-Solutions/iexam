using System.Diagnostics.Metrics;

namespace iExam.Web.Observability;

/// <summary>
/// Domain metrics for the exam platform, emitted through a single <see cref="Meter"/> that the OpenTelemetry
/// pipeline collects and exports (docs/08). Registered as a singleton; hosts resolve it and record at the key
/// lifecycle points (attempt start/submit, scoring, notification dispatch). Counters are monotonic; dashboards
/// and alerts derive rates from them.
/// </summary>
public sealed class IExamMetrics : IDisposable
{
    public const string MeterName = "iExam.Platform";

    private readonly Meter _meter;
    private readonly Counter<long> _attemptsStarted;
    private readonly Counter<long> _attemptsSubmitted;
    private readonly Counter<long> _resultsScored;
    private readonly Counter<long> _notificationsSent;

    public IExamMetrics(IMeterFactory meterFactory)
    {
        _meter = meterFactory.Create(MeterName);
        _attemptsStarted = _meter.CreateCounter<long>("iexam.attempts.started", unit: "{attempt}", description: "Exam attempts started.");
        _attemptsSubmitted = _meter.CreateCounter<long>("iexam.attempts.submitted", unit: "{attempt}", description: "Exam attempts submitted (candidate or auto).");
        _resultsScored = _meter.CreateCounter<long>("iexam.results.scored", unit: "{result}", description: "Results calculated into res.Results.");
        _notificationsSent = _meter.CreateCounter<long>("iexam.notifications.sent", unit: "{message}", description: "Outbound notifications dispatched.");
    }

    public void AttemptStarted() => _attemptsStarted.Add(1);

    /// <summary>reason: 0 = candidate, 1 = timeout, 2 = disqualified.</summary>
    public void AttemptSubmitted(int reason) =>
        _attemptsSubmitted.Add(1, new KeyValuePair<string, object?>("reason", reason switch { 1 => "timeout", 2 => "disqualified", _ => "candidate" }));

    public void ResultScored(string outcome) =>
        _resultsScored.Add(1, new KeyValuePair<string, object?>("outcome", outcome));

    public void NotificationSent(string channel) =>
        _notificationsSent.Add(1, new KeyValuePair<string, object?>("channel", channel));

    public void Dispose() => _meter.Dispose();
}
