using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Identity.Authorization;
using iExam.SharedKernel.Multitenancy;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

/// <summary>
/// Read access to the append-only audit trail (docs/04). The list view returns metadata only; the
/// before/after detail of a change — including authorized parameter overrides — is a separate, more tightly
/// scoped endpoint, so the Board can always see that an override occurred while who sees the detail is
/// controlled by permission (the open-and-audited override model).
/// </summary>
public static class AuditEndpoints
{
    public static void MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/audit", async (
            string? entityType, string? action, long? institutionId,
            DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int? skip, int? take,
            AppDbContext db, ITenantContext tenant, CancellationToken ct) =>
        {
            var query = db.Set<AuditLogEntry>().AsNoTracking().AsQueryable();

            // Tenant scope: Board sees all; institution-scoped callers see only their institutions' rows.
            if (!tenant.IsBoardScope)
            {
                var ids = tenant.InstitutionIds;
                query = query.Where(a => a.InstitutionId != null && ids.Contains(a.InstitutionId.Value));
            }

            if (!string.IsNullOrWhiteSpace(entityType))
            {
                query = query.Where(a => a.EntityType == entityType);
            }

            if (!string.IsNullOrWhiteSpace(action))
            {
                query = query.Where(a => a.Action == action);
            }

            if (institutionId is not null)
            {
                query = query.Where(a => a.InstitutionId == institutionId);
            }

            if (fromUtc is not null)
            {
                query = query.Where(a => a.OccurredAtUtc >= fromUtc);
            }

            if (toUtc is not null)
            {
                query = query.Where(a => a.OccurredAtUtc <= toUtc);
            }

            var page = Math.Clamp(take ?? 50, 1, 200);
            var offset = Math.Max(skip ?? 0, 0);

            var rows = await query.OrderByDescending(a => a.Id)
                .Skip(offset).Take(page)
                .Select(a => new
                {
                    a.Id, a.OccurredAtUtc, a.ActorType, a.ActorId, a.ActorRole, a.InstitutionId,
                    a.Action, a.EntityType, a.EntityPublicId, a.Reason, HasDetail = a.BeforeJson != null || a.AfterJson != null
                })
                .ToListAsync(ct);

            return Results.Ok(rows);
        }).RequireAuthorization(Policy.Permission(Permissions.AuditView));

        // Full before/after detail of one entry — separately gated (override-detail permission).
        app.MapGet("/api/v1/audit/{id:long}", async (long id, AppDbContext db, ITenantContext tenant, CancellationToken ct) =>
        {
            var a = await db.Set<AuditLogEntry>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (a is null || (!tenant.IsBoardScope && (a.InstitutionId is null || !tenant.InstitutionIds.Contains(a.InstitutionId.Value))))
            {
                return Results.NotFound();
            }

            return Results.Ok(new
            {
                a.Id, a.OccurredAtUtc, a.ActorType, a.ActorId, a.ActorRole, a.InstitutionId,
                a.Action, a.EntityType, a.EntityPublicId, a.Reason, a.BeforeJson, a.AfterJson,
                a.IpAddress, a.UserAgent, a.CorrelationId, a.PrevHash, a.Hash
            });
        }).RequireAuthorization(Policy.Permission(Permissions.AuditViewOverrideDetail));
    }
}
