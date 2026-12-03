using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace iExam.Web.Health;

/// <summary>Readiness probe: opens a pooled connection and runs <c>SELECT 1</c>. Tagged "ready".</summary>
public sealed class SqlServerHealthCheck(string connectionString) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT 1";
            cmd.CommandTimeout = 3;
            _ = await cmd.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy("Database reachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database unreachable.", ex);
        }
    }
}

public static class HealthRegistration
{
    public static IHealthChecksBuilder AddSqlServerReadiness(this IHealthChecksBuilder builder, string connectionString)
        => builder.AddCheck("sqlserver", new SqlServerHealthCheck(connectionString), tags: ["ready"]);
}
