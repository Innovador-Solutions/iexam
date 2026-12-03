using iExam.Infrastructure.Multitenancy;
using iExam.SharedKernel.Multitenancy;
using Microsoft.Data.SqlClient;

namespace iExam.Modules.Delivery.Application;

/// <summary>
/// Opens raw SQL connections for the Dapper-based delivery hot path, with the caller's tenant SESSION_CONTEXT
/// applied so RLS-protected reg/res reads work. Delivery runs server-authoritative (Board-scoped) — candidate
/// ownership is enforced by the three-factor credential and session token, not the DB tenant predicate.
/// </summary>
public sealed class DeliveryConnectionFactory(string connectionString, ITenantContext tenant)
{
    public Task<SqlConnection> OpenAsync(CancellationToken ct) => TenantSessionContext.OpenAsync(connectionString, tenant, ct);
}
