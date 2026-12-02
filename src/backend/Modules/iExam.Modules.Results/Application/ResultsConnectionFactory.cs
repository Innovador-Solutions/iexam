using iExam.Infrastructure.Multitenancy;
using iExam.SharedKernel.Multitenancy;
using Microsoft.Data.SqlClient;

namespace iExam.Modules.Results.Application;

/// <summary>Opens Dapper connections with the caller's tenant SESSION_CONTEXT applied (RLS defence in depth).</summary>
public sealed class ResultsConnectionFactory(string connectionString, ITenantContext tenant)
{
    public Task<SqlConnection> OpenAsync(CancellationToken ct) => TenantSessionContext.OpenAsync(connectionString, tenant, ct);
}
