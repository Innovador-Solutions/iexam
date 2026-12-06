using System.Text.Json;
using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Delivery.Application;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.Monitoring.Application;
using iExam.SharedKernel.Multitenancy;
using iExam.Web;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record ExtendTimeApi(int AddMinutes, string Reason);
public sealed record ReopenAttemptApi(int AddMinutes, string Reason);
public sealed record DisqualifyAttemptApi(string Reason);
public sealed record RaiseIncidentApi(Guid? AttemptPublicId, Guid? RegistrationPublicId, string Type, string Description);

/// <summary>
/// The exam controller's live console (docs §incidents): a per-candidate view of an in-flight examination and
/// the three interventions — grant extra time, reopen a finished-but-unscored attempt, disqualify — plus an
/// incident log kept in the immutable audit trail. Every write is permission-gated and carries a reason.
/// </summary>
public static class LiveControlEndpoints
{
    private const string IncidentEntity = "ExamIncident";

    public static void MapLiveControlEndpoints(this IEndpointRouteBuilder app)
    {
        // --- Per-candidate operational readiness: credential / admit card / attendance (prep screen). ---
        app.MapGet("/api/v1/monitoring/examinations/{examPublicId:guid}/operations", async (
            Guid examPublicId, MonitoringQueries q, ITenantContext tenant, CancellationToken ct) =>
            Results.Ok(await q.GetOperationsAsync(examPublicId, Scope(tenant), ct)))
            .RequireAuthorization(Policy.Permission(Permissions.ReportsView));

        // --- Per-candidate live attempt state (controller working set). ---
        app.MapGet("/api/v1/monitoring/examinations/{examPublicId:guid}/candidates", async (
            Guid examPublicId, MonitoringQueries q, ITenantContext tenant, CancellationToken ct) =>
            Results.Ok(await q.GetLiveCandidatesAsync(examPublicId, Scope(tenant), ct)))
            .RequireAuthorization(Policy.Permission(Permissions.MonitoringView));

        // --- Interventions on a single attempt. ---
        app.MapPost("/api/v1/attempts/{publicId:guid}/extend", async (
            Guid publicId, ExtendTimeApi r, AttemptControlService svc, CancellationToken ct) =>
            (await svc.ExtendTimeAsync(publicId, r.AddMinutes, r.Reason, ct)).ToHttpResult(x => Results.Ok(x)))
            .RequireAuthorization(Policy.Permission(Permissions.TimeExtend));

        app.MapPost("/api/v1/attempts/{publicId:guid}/reopen", async (
            Guid publicId, ReopenAttemptApi r, AttemptControlService svc, CancellationToken ct) =>
            (await svc.ReopenAsync(publicId, r.AddMinutes, r.Reason, ct)).ToHttpResult(x => Results.Ok(x)))
            .RequireAuthorization(Policy.Permission(Permissions.AttemptsReopen));

        app.MapPost("/api/v1/attempts/{publicId:guid}/disqualify", async (
            Guid publicId, DisqualifyAttemptApi r, AttemptControlService svc, CancellationToken ct) =>
            (await svc.DisqualifyAsync(publicId, r.Reason, ct)).ToHttpResult(x => Results.Ok(x)))
            .RequireAuthorization(Policy.Permission(Permissions.AttemptsDisqualify));

        // --- Incident log (append-only, stored in the audit trail keyed by the examination). ---
        app.MapPost("/api/v1/examinations/{examPublicId:guid}/incidents", async (
            Guid examPublicId, RaiseIncidentApi r, AppDbContext db, IAuditWriter audit, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(r.Type) || string.IsNullOrWhiteSpace(r.Description))
            {
                return Results.BadRequest(new { code = "incident.invalid", message = "An incident type and description are required." });
            }

            var exists = await db.Database
                .SqlQuery<int>($"SELECT COUNT(1) AS Value FROM exam.Examinations WHERE PublicId = {examPublicId}")
                .FirstOrDefaultAsync(ct);
            if (exists == 0)
            {
                return Results.NotFound(new { code = "examination.not_found" });
            }

            audit.Write("incident.raised", IncidentEntity, examPublicId.ToString(),
                after: new { r.Type, r.AttemptPublicId, r.RegistrationPublicId },
                reason: r.Description);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/examinations/{examPublicId}/incidents", new { raised = true });
        }).RequireAuthorization(Policy.Permission(Permissions.IncidentsManage));

        app.MapGet("/api/v1/examinations/{examPublicId:guid}/incidents", async (
            Guid examPublicId, AppDbContext db, ITenantContext tenant, CancellationToken ct) =>
        {
            var query = db.Set<AuditLogEntry>().AsNoTracking()
                .Where(a => a.EntityType == IncidentEntity && a.EntityPublicId == examPublicId.ToString());
            if (!tenant.IsBoardScope)
            {
                var ids = tenant.InstitutionIds;
                query = query.Where(a => a.InstitutionId != null && ids.Contains(a.InstitutionId.Value));
            }

            var rows = await query.OrderByDescending(a => a.Id).Take(500)
                .Select(a => new { a.Id, a.OccurredAtUtc, a.ActorId, a.ActorRole, a.Reason, a.AfterJson })
                .ToListAsync(ct);

            // Surface the stored type / references without exposing the raw audit envelope.
            var incidents = rows.Select(a =>
            {
                string? type = null, attempt = null, registration = null;
                try
                {
                    if (a.AfterJson is not null)
                    {
                        using var doc = JsonDocument.Parse(a.AfterJson);
                        var root = doc.RootElement;
                        type = Prop(root, "Type");
                        attempt = Prop(root, "AttemptPublicId");
                        registration = Prop(root, "RegistrationPublicId");
                    }
                }
                catch (JsonException) { /* tolerate legacy/hand-written entries */ }

                return new
                {
                    a.Id, a.OccurredAtUtc, a.ActorId, a.ActorRole,
                    Type = type, Description = a.Reason,
                    AttemptPublicId = attempt, RegistrationPublicId = registration
                };
            }).ToList();

            return Results.Ok(incidents);
        }).RequireAuthorization(Policy.Permission(Permissions.MonitoringView));
    }

    private static string? Prop(JsonElement root, string name)
        => root.TryGetProperty(name, out var v) && v.ValueKind is not JsonValueKind.Null
            ? v.ToString()
            : null;

    private static long[]? Scope(ITenantContext tenant)
        => tenant.IsBoardScope ? null : tenant.InstitutionIds.ToArray();
}
