using iExam.Modules.Identity.Authorization;
using iExam.Modules.Monitoring.Application;
using iExam.SharedKernel.Multitenancy;

namespace iExam.Hosts.Api.Endpoints;

/// <summary>
/// Operational dashboards (docs/08): live exam progress, results analytics and a system-health panel.
/// Read-only and tenant-scoped — Board callers see every institution, institution-scoped callers see only
/// their own, resolved server-side from the authenticated principal (never a client-supplied id).
/// </summary>
public static class MonitoringEndpoints
{
    public static void MapMonitoringEndpoints(this IEndpointRouteBuilder app)
    {
        // Live operational board: attempt progress for examinations currently in a live window.
        app.MapGet("/api/v1/monitoring/live", async (MonitoringQueries q, ITenantContext tenant, CancellationToken ct) =>
            Results.Ok(await q.GetLiveAsync(Scope(tenant), ct)))
            .RequireAuthorization(Policy.Permission(Permissions.MonitoringView));

        // Results analytics for one examination (pass/fail/absent/withheld, averages, grade distribution).
        app.MapGet("/api/v1/monitoring/examinations/{examPublicId:guid}/results-summary", async (
            Guid examPublicId, MonitoringQueries q, ITenantContext tenant, CancellationToken ct) =>
        {
            var summary = await q.GetResultsSummaryAsync(examPublicId, Scope(tenant), ct);
            return summary is null ? Results.NotFound() : Results.Ok(summary);
        }).RequireAuthorization(Policy.Permission(Permissions.ReportsView));

        // Board-level health snapshot: queue depths and stuck work (for the ops panel / alerting).
        app.MapGet("/api/v1/monitoring/health", async (MonitoringQueries q, CancellationToken ct) =>
            Results.Ok(await q.GetHealthAsync(ct)))
            .RequireAuthorization(Policy.Permission(Permissions.MonitoringView));
    }

    // Board scope => null (all institutions). Otherwise the caller's resolved institution id set.
    private static long[]? Scope(ITenantContext tenant)
        => tenant.IsBoardScope ? null : tenant.InstitutionIds.ToArray();
}
