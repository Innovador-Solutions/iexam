using System.Data.Common;
using iExam.SharedKernel.Multitenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace iExam.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Sets SQL Server <c>SESSION_CONTEXT</c> when a pooled connection opens, so Row-Level Security predicates
/// can enforce tenant isolation at the database tier (defense in depth behind EF query filters). The keys
/// are marked read-only so application SQL cannot overwrite them within the connection's lifetime.
/// </summary>
public sealed class TenantSessionContextInterceptor(ITenantContext tenant) : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        SetContext(connection);
        base.ConnectionOpened(connection, eventData);
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await SetContextAsync(connection, cancellationToken);
        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    private void SetContext(DbConnection connection)
    {
        if (connection is not SqlConnection)
        {
            return;
        }

        using var command = connection.CreateCommand();
        Configure(command);
        command.ExecuteNonQuery();
    }

    private async Task SetContextAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        if (connection is not SqlConnection)
        {
            return;
        }

        await using var command = connection.CreateCommand();
        Configure(command);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private void Configure(DbCommand command)
    {
        // read_only = 1 prevents later statements on this connection from changing the isolation keys.
        command.CommandText = """
            EXEC sp_set_session_context @key = N'is_board', @value = @isBoard, @read_only = 1;
            EXEC sp_set_session_context @key = N'institution_ids', @value = @institutionIds, @read_only = 1;
            """;

        AddParameter(command, "@isBoard", tenant.IsBoardScope ? 1 : 0);
        AddParameter(command, "@institutionIds", tenant.InstitutionIds.Count == 0
            ? string.Empty
            : string.Join(',', tenant.InstitutionIds));
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
