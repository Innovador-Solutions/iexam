using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.Organization.Domain;
using iExam.SharedKernel.Pagination;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record CreateInstitutionRequest(string Code, string Name, string? ContactEmail, string? ContactPhone, string? Address);
public sealed record InstitutionDto(Guid PublicId, string Code, string Name, string Status);
public sealed record CreateCampusRequest(Guid InstitutionPublicId, string Code, string Name, string? Address);
public sealed record CampusDto(Guid PublicId, string Code, string Name, string Status);
public sealed record CreateVenueRequest(string Code, string Name, Guid? CampusPublicId, int? Capacity, string? Address);
public sealed record VenueDto(Guid PublicId, string Code, string Name, int? Capacity, string Status);

public static class OrganizationEndpoints
{
    public static void MapOrganizationEndpoints(this IEndpointRouteBuilder app)
    {
        var inst = app.MapGroup("/api/v1/institutions").RequireAuthorization();

        // List — automatically tenant-filtered (Board sees all; an institution user sees only its own).
        inst.MapGet("/", async (AppDbContext db, int page = 1, int pageSize = 25) =>
        {
            var req = new PageRequest(page, pageSize);
            var query = db.Set<Institution>().AsNoTracking().OrderBy(i => i.Code);
            var total = await query.LongCountAsync();
            var items = await query.Skip(req.Skip).Take(req.NormalizedPageSize)
                .Select(i => new InstitutionDto(i.PublicId, i.Code, i.Name, i.Status.ToString()))
                .ToListAsync();
            return Results.Ok(new PagedResult<InstitutionDto>(items, req.NormalizedPage, req.NormalizedPageSize, total));
        }).RequireAuthorization(Policy.Permission(Permissions.ReportsView));

        // Create — Board-only via permission; audited; RLS BLOCK predicate permits Board inserts.
        inst.MapPost("/", async (CreateInstitutionRequest request, AppDbContext db, IAuditWriter audit) =>
        {
            if (await db.Set<Institution>().IgnoreQueryFilters().AnyAsync(i => i.Code == request.Code))
            {
                return Results.Conflict(new { errorCode = "institution.duplicate_code", message = "Code already exists." });
            }

            var entity = new Institution
            {
                Code = request.Code,
                Name = request.Name,
                ContactEmail = request.ContactEmail,
                ContactPhone = request.ContactPhone,
                Address = request.Address,
            };
            db.Add(entity);
            audit.Write("institution.created", nameof(Institution), entity.PublicId.ToString(), after: request);
            await db.SaveChangesAsync();
            return Results.Created($"/api/v1/institutions/{entity.PublicId}",
                new InstitutionDto(entity.PublicId, entity.Code, entity.Name, entity.Status.ToString()));
        }).RequireAuthorization(Policy.Permission(Permissions.InstitutionsManage));

        // --- Campuses ---
        var campus = app.MapGroup("/api/v1/campuses").RequireAuthorization();
        campus.MapPost("/", async (CreateCampusRequest request, AppDbContext db, IAuditWriter audit) =>
        {
            var institution = await db.Set<Institution>().FirstOrDefaultAsync(i => i.PublicId == request.InstitutionPublicId);
            if (institution is null)
            {
                return Results.NotFound(new { errorCode = "institution.not_found" });
            }

            var entity = new Campus
            {
                InstitutionId = institution.Id,
                Code = request.Code,
                Name = request.Name,
                Address = request.Address,
            };
            db.Add(entity);
            audit.Write("campus.created", nameof(Campus), entity.PublicId.ToString(), after: request);
            await db.SaveChangesAsync();
            return Results.Created($"/api/v1/campuses/{entity.PublicId}",
                new CampusDto(entity.PublicId, entity.Code, entity.Name, entity.Status.ToString()));
        }).RequireAuthorization(Policy.Permission(Permissions.CampusesManage));

        campus.MapGet("/", async (AppDbContext db) =>
        {
            var items = await db.Set<Campus>().AsNoTracking().OrderBy(c => c.Code)
                .Select(c => new CampusDto(c.PublicId, c.Code, c.Name, c.Status.ToString())).ToListAsync();
            return Results.Ok(items);
        }).RequireAuthorization(Policy.Permission(Permissions.ReportsView));

        // --- Venues (Board/Registrar master data; not tenant-owned) ---
        var venue = app.MapGroup("/api/v1/venues").RequireAuthorization();
        venue.MapPost("/", async (CreateVenueRequest request, AppDbContext db, IAuditWriter audit) =>
        {
            long? campusId = null;
            if (request.CampusPublicId is { } cpid)
            {
                var campusEntity = await db.Set<Campus>().IgnoreQueryFilters().FirstOrDefaultAsync(c => c.PublicId == cpid);
                campusId = campusEntity?.Id;
            }

            var entity = new ExamVenue
            {
                Code = request.Code,
                Name = request.Name,
                CampusId = campusId,
                Capacity = request.Capacity,
                Address = request.Address,
            };
            db.Add(entity);
            audit.Write("venue.created", nameof(ExamVenue), entity.PublicId.ToString(), after: request);
            await db.SaveChangesAsync();
            return Results.Created($"/api/v1/venues/{entity.PublicId}",
                new VenueDto(entity.PublicId, entity.Code, entity.Name, entity.Capacity, entity.Status.ToString()));
        }).RequireAuthorization(Policy.Permission(Permissions.VenuesManage));

        venue.MapGet("/", async (AppDbContext db) =>
        {
            var items = await db.Set<ExamVenue>().AsNoTracking().OrderBy(v => v.Code)
                .Select(v => new VenueDto(v.PublicId, v.Code, v.Name, v.Capacity, v.Status.ToString())).ToListAsync();
            return Results.Ok(items);
        }).RequireAuthorization(Policy.Permission(Permissions.ReportsView));
    }
}
