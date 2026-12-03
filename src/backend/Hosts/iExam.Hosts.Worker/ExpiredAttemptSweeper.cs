using Dapper;
using Microsoft.Data.SqlClient;

namespace iExam.Hosts.Worker;

/// <summary>
/// Server-authoritative auto-submit: every 15 s, finalizes a batch of attempts whose server deadline (plus
/// grace) has passed, independent of the candidate's client. Backs the timer-expiry guarantee in docs/06.
/// </summary>
public sealed class ExpiredAttemptSweeper(
    IConfiguration configuration, ILogger<ExpiredAttemptSweeper> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);
    private readonly string _connectionString = configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("No connection string configured.");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var conn = new SqlConnection(_connectionString);
                var swept = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                    "dlv.usp_SweepExpiredAttemptsReal",
                    new { GraceSeconds = 5, BatchSize = 500 },
                    commandType: System.Data.CommandType.StoredProcedure, cancellationToken: stoppingToken));
                if (swept > 0)
                {
                    logger.LogInformation("Auto-submitted {Count} expired attempts.", swept);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Expired-attempt sweep failed; will retry next tick.");
            }
        }
    }
}
