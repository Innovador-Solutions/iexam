using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.Organization.Domain;
using iExam.SharedKernel.Pagination;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record CreateInstitutionRequest(string Code, string Name, string? ContactEmail, string? ContactPhone, string? Address);
public sealed record UpdateInstitutionRequest(string Name, string? ContactEmail, string? ContactPhone, string? Address);
public sealed record InstitutionDto(Guid PublicId, string Code, string Name, string Status);
public sealed record CreateCampusRequest(Guid InstitutionPublicId, string Code, string Name, string? Address);
public sealed record UpdateCampusRequest(string Name, string? Address);
public sealed record CampusDto(Guid PublicId, string Code, string Name, string Status, Guid? InstitutionPublicId);
public sealed record CreateVenueRequest(string Code, string Name, Guid? CampusPublicId, int? Capacity, string? Address);
public sealed record UpdateVenueRequest(string Name, int? Capacity, string? Address);
public sealed record VenueDto(Guid PublicId, string Code, string Name, int? Capacity, string Status);
public sealed record SetStatusRequest(string Status);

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

        // Edit institution details (not its code — that is immutable identity).
        inst.MapPut("/{publicId:guid}", async (Guid publicId, UpdateInstitutionRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            var i = await db.Set<Institution>().FirstOrDefaultAsync(x => x.PublicId == publicId);
            if (i is null)
            {
                return Results.NotFound(new { errorCode = "institution.not_found" });
            }

            var before = new { i.Name, i.ContactEmail, i.ContactPhone, i.Address };
            i.Name = r.Name;
            i.ContactEmail = r.ContactEmail;
            i.ContactPhone = r.ContactPhone;
            i.Address = r.Address;
            audit.Write("institution.updated", nameof(Institution), i.PublicId.ToString(), before: before, after: r);
            await db.SaveChangesAsync();
            return Results.Ok(new InstitutionDto(i.PublicId, i.Code, i.Name, i.Status.ToString()));
        }).RequireAuthorization(Policy.Permission(Permissions.InstitutionsManage));

        // Suspend / reactivate / close an institution.
        inst.MapPost("/{publicId:guid}/status", async (Guid publicId, SetStatusRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            if (!Enum.TryParse<InstitutionStatus>(r.Status, true, out var status))
            {
                return Results.BadRequest(new { errorCode = "institution.invalid_status", message = "Status must be Active, Suspended or Closed." });
            }

            var i = await db.Set<Institution>().FirstOrDefaultAsync(x => x.PublicId == publicId);
            if (i is null)
            {
                return Results.NotFound(new { errorCode = "institution.not_found" });
            }

            var before = new { Status = i.Status.ToString() };
            i.Status = status;
            audit.Write("institution.status_changed", nameof(Institution), i.PublicId.ToString(),
                before: before, after: new { Status = status.ToString() });
            await db.SaveChangesAsync();
            return Results.NoContent();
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
                new CampusDto(entity.PublicId, entity.Code, entity.Name, entity.Status.ToString(), institution.PublicId));
        }).RequireAuthorization(Policy.Permission(Permissions.CampusesManage));

        campus.MapGet("/", async (AppDbContext db) =>
        {
            var items = await (
                from c in db.Set<Campus>().AsNoTracking()
                join i in db.Set<Institution>().AsNoTracking() on c.InstitutionId equals i.Id into ij
                from i in ij.DefaultIfEmpty()
                orderby c.Code
                select new CampusDto(c.PublicId, c.Code, c.Name, c.Status.ToString(), i != null ? i.PublicId : (Guid?)null)
            ).ToListAsync();
            return Results.Ok(items);
        }).RequireAuthorization(Policy.Permission(Permissions.ReportsView));

        campus.MapPut("/{publicId:guid}", async (Guid publicId, UpdateCampusRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            var c = await db.Set<Campus>().FirstOrDefaultAsync(x => x.PublicId == publicId);
            if (c is null)
            {
                return Results.NotFound(new { errorCode = "campus.not_found" });
            }

            var before = new { c.Name, c.Address };
            c.Name = r.Name;
            c.Address = r.Address;
            audit.Write("campus.updated", nameof(Campus), c.PublicId.ToString(), before: before, after: r);
            await db.SaveChangesAsync();
            return Results.Ok(new CampusDto(c.PublicId, c.Code, c.Name, c.Status.ToString(),
                (await db.Set<Institution>().AsNoTracking().FirstOrDefaultAsync(i => i.Id == c.InstitutionId))?.PublicId));
        }).RequireAuthorization(Policy.Permission(Permissions.CampusesManage));

        campus.MapPost("/{publicId:guid}/status", async (Guid publicId, SetStatusRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            if (!Enum.TryParse<CampusStatus>(r.Status, true, out var status))
            {
                return Results.BadRequest(new { errorCode = "campus.invalid_status", message = "Status must be Active or Inactive." });
            }

            var c = await db.Set<Campus>().FirstOrDefaultAsync(x => x.PublicId == publicId);
            if (c is null)
            {
                return Results.NotFound(new { errorCode = "campus.not_found" });
            }

            var before = new { Status = c.Status.ToString() };
            c.Status = status;
            audit.Write("campus.status_changed", nameof(Campus), c.PublicId.ToString(), before: before, after: new { Status = status.ToString() });
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(Policy.Permission(Permissions.CampusesManage));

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

        venue.MapPut("/{publicId:guid}", async (Guid publicId, UpdateVenueRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            var v = await db.Set<ExamVenue>().FirstOrDefaultAsync(x => x.PublicId == publicId);
            if (v is null)
            {
                return Results.NotFound(new { errorCode = "venue.not_found" });
            }

            var before = new { v.Name, v.Capacity, v.Address };
            v.Name = r.Name;
            v.Capacity = r.Capacity;
            v.Address = r.Address;
            audit.Write("venue.updated", nameof(ExamVenue), v.PublicId.ToString(), before: before, after: r);
            await db.SaveChangesAsync();
            return Results.Ok(new VenueDto(v.PublicId, v.Code, v.Name, v.Capacity, v.Status.ToString()));
        }).RequireAuthorization(Policy.Permission(Permissions.VenuesManage));

        venue.MapPost("/{publicId:guid}/status", async (Guid publicId, SetStatusRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            if (!Enum.TryParse<VenueStatus>(r.Status, true, out var status))
            {
                return Results.BadRequest(new { errorCode = "venue.invalid_status", message = "Status must be Active or Inactive." });
            }

            var v = await db.Set<ExamVenue>().FirstOrDefaultAsync(x => x.PublicId == publicId);
            if (v is null)
            {
                return Results.NotFound(new { errorCode = "venue.not_found" });
            }

            var before = new { Status = v.Status.ToString() };
            v.Status = status;
            audit.Write("venue.status_changed", nameof(ExamVenue), v.PublicId.ToString(), before: before, after: new { Status = status.ToString() });
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(Policy.Permission(Permissions.VenuesManage));
    }
}
