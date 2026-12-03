using Dapper;
using iExam.Modules.Results.Application;
using iExam.Modules.Results.Domain;
using iExam.Web.Observability;
using Microsoft.Data.SqlClient;

namespace iExam.Hosts.Worker;

/// <summary>
/// Scores finalized attempts that have no current result yet. The candidate submit path (ExamApi) scores
/// inline and advances the attempt to Scored (4); this drain covers server auto-submits (the sweeper only
/// transitions to AutoSubmitted) and disqualifications. Idempotent: <see cref="ResultService.ScoreExistingAsync"/>
/// returns the existing result if one was written concurrently.
/// </summary>
public sealed class ResultScoringDrain(
    IServiceProvider services, IConfiguration configuration, ILogger<ResultScoringDrain> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);
    private readonly string _connectionString = configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("No connection string configured.");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                List<long> attemptIds;
                await using (var conn = new SqlConnection(_connectionString))
                {
                    // Submitted (1), AutoSubmitted (2) or Disqualified (3) attempts not yet scored (Status < 4),
                    // with no current result row. Scoring advances the attempt to Scored (4).
                    attemptIds = (await conn.QueryAsync<long>(new CommandDefinition("""
                        SELECT TOP (200) a.Id
                        FROM dlv.Attempts a
                        WHERE a.Status IN (1, 2, 3)
                          AND NOT EXISTS (SELECT 1 FROM res.Results r WHERE r.AttemptId = a.Id AND r.IsCurrent = 1)
                        ORDER BY a.SubmittedAtUtc
                        """, cancellationToken: stoppingToken))).ToList();
                }

                if (attemptIds.Count == 0)
                {
                    continue;
                }

                var scored = 0;
                foreach (var attemptId in attemptIds)
                {
                    using var scope = services.CreateScope();
                    var results = scope.ServiceProvider.GetRequiredService<ResultService>();
                    var metrics = scope.ServiceProvider.GetRequiredService<IExamMetrics>();
                    var outcome = await results.ScoreExistingAsync(attemptId, stoppingToken);
                    if (outcome.IsSuccess)
                    {
                        scored++;
                        if (!outcome.Value.AlreadyScored)
                        {
                            metrics.ResultScored(((ResultOutcome)outcome.Value.Outcome).ToString());
                        }
                    }
                    else
                    {
                        logger.LogWarning("Could not score attempt {AttemptId}: {Error}", attemptId, outcome.Error.Code);
                    }
                }

                logger.LogInformation("Scored {Count} finalized attempts.", scored);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Result scoring drain failed; will retry next tick.");
            }
        }
    }
}
