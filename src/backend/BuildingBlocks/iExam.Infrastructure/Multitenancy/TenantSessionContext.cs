using iExam.SharedKernel.Multitenancy;
using Microsoft.Data.SqlClient;

namespace iExam.Infrastructure.Multitenancy;

/// <summary>
/// Applies the tenant <c>SESSION_CONTEXT</c> (is_board + institution_ids) to a raw ADO/Dapper connection,
/// mirroring <see cref="Interceptors.TenantSessionContextInterceptor"/> for the EF path. Row-Level Security
/// predicates read these keys, so every connection that touches an RLS-protected table must set them — a
/// connection with no context is treated as non-Board with no institutions and therefore sees no rows.
/// System/back-end processes (delivery, scoring, pre-auth lookups) pass a Board-scoped context by design;
/// the staff API passes the caller's resolved scope so RLS enforces isolation as defence in depth.
/// </summary>
public static class TenantSessionContext
{
    // read_only = 1 stops later statements on the same pooled connection from changing the isolation keys.
    private const string Sql = """
        EXEC sp_set_session_context @key = N'is_board', @value = @isBoard, @read_only = 1;
        EXEC sp_set_session_context @key = N'institution_ids', @value = @institutionIds, @read_only = 1;
        """;

    /// <summary>Opens a new connection and applies the caller's tenant context before any query runs.</summary>
    public static async Task<SqlConnection> OpenAsync(string connectionString, ITenantContext tenant, CancellationToken ct)
    {
        var conn = new SqlConnection(connectionString);
        try
        {
            await conn.OpenAsync(ct);
            await ApplyAsync(conn, tenant, ct);
            return conn;
        }
        catch
        {
            await conn.DisposeAsync();
            throw;
        }
    }

    public static async Task ApplyAsync(SqlConnection connection, ITenantContext tenant, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = Sql;
        command.Parameters.AddWithValue("@isBoard", tenant.IsBoardScope ? 1 : 0);
        command.Parameters.AddWithValue("@institutionIds",
            tenant.InstitutionIds.Count == 0 ? string.Empty : string.Join(',', tenant.InstitutionIds));
        await command.ExecuteNonQueryAsync(ct);
    }
}
