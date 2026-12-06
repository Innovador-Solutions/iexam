using System.Globalization;
using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Identity;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.Identity.Domain;
using iExam.Modules.Organization.Domain;
using iExam.SharedKernel.Time;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record RoleDto(Guid PublicId, string Code, string Name, string Level, bool IsSystem, int PermissionCount);
public sealed record UserRoleDto(Guid PublicId, string RoleCode, string RoleName, string ScopeType, Guid? InstitutionPublicId, string? InstitutionName);
public sealed record StaffUserDto(long Id, string UserName, string FullName, string? Email, string Status, Guid? InstitutionPublicId, string? InstitutionName, IReadOnlyList<UserRoleDto> Roles);
public sealed record CreateUserRequest(string UserName, string FullName, string? Email, string Password, Guid? InstitutionPublicId, string? Designation);
public sealed record AssignRoleRequest(Guid RolePublicId, string ScopeType, Guid? InstitutionPublicId);
public sealed record SetUserStatusRequest(string Status);

public static class IdentityManagementEndpoints
{
    public static void MapIdentityManagementEndpoints(this IEndpointRouteBuilder app)
    {
        // User/role administration is a Board-level function. Institution-admin self-service can follow later.
        static IResult? RequireBoard(HttpContext http) =>
            http.User.HasClaim(AuthorizationClaims.BoardScope, "1")
                ? null
                : Results.Problem("User administration is available to Board administrators.", statusCode: StatusCodes.Status403Forbidden);

        // --- Roles (read-only catalogue; used to pick a role when assigning) ---
        app.MapGet("/api/v1/roles", async (AppDbContext db) =>
        {
            var rows = await db.Set<SecurityRole>().AsNoTracking().OrderBy(r => r.Level).ThenBy(r => r.Name)
                .Select(r => new RoleDto(r.PublicId, r.Code, r.Name, r.Level.ToString(), r.IsSystem, r.Permissions.Count))
                .ToListAsync();
            return Results.Ok(rows);
        }).RequireAuthorization(Policy.Permission(Permissions.UsersManage));

        // --- Users ---
        app.MapGet("/api/v1/users", async (AppDbContext db, IClock clock, HttpContext http) =>
        {
            if (RequireBoard(http) is { } forbid) return forbid;

            var users = await db.Set<AppUser>().AsNoTracking().OrderBy(u => u.UserName).Take(1000)
                .Select(u => new { u.Id, u.UserName, u.FullName, u.Email, Status = u.Status.ToString(), u.InstitutionId })
                .ToListAsync();

            var userIds = users.Select(u => u.Id).ToList();
            var now = clock.UtcNow;
            var assignments = await (from a in db.Set<UserRoleAssignment>().AsNoTracking()
                                     where userIds.Contains(a.UserId) && (a.ValidTo == null || a.ValidTo > now)
                                     join r in db.Set<SecurityRole>() on a.RoleId equals r.Id
                                     select new { a.UserId, a.PublicId, RoleCode = r.Code, RoleName = r.Name, a.ScopeType, a.ScopeId })
                .ToListAsync();

            // Resolve institution ids (user home + Institution-scoped assignments) to public id + name.
            var instIds = users.Where(u => u.InstitutionId != null).Select(u => u.InstitutionId!.Value)
                .Concat(assignments.Where(a => a.ScopeId != null).Select(a => a.ScopeId!.Value))
                .Distinct().ToList();
            var insts = await db.Set<Institution>().AsNoTracking().IgnoreQueryFilters()
                .Where(i => instIds.Contains(i.Id))
                .Select(i => new { i.Id, i.PublicId, i.Name }).ToListAsync();
            var instById = insts.ToDictionary(i => i.Id);

            var result = users.Select(u => new StaffUserDto(
                u.Id, u.UserName ?? "", u.FullName, u.Email, u.Status,
                u.InstitutionId is { } hid && instById.TryGetValue(hid, out var hi) ? hi.PublicId : null,
                u.InstitutionId is { } hid2 && instById.TryGetValue(hid2, out var hi2) ? hi2.Name : null,
                assignments.Where(a => a.UserId == u.Id).Select(a => new UserRoleDto(
                    a.PublicId, a.RoleCode, a.RoleName, a.ScopeType.ToString(),
                    a.ScopeId is { } sid && instById.TryGetValue(sid, out var si) ? si.PublicId : null,
                    a.ScopeId is { } sid2 && instById.TryGetValue(sid2, out var si2) ? si2.Name : null))
                    .ToList()))
                .ToList();

            return Results.Ok(result);
        }).RequireAuthorization(Policy.Permission(Permissions.UsersManage));

        app.MapPost("/api/v1/users", async (
            CreateUserRequest request, AppDbContext db, UserManager<AppUser> users, IClock clock, IAuditWriter audit, HttpContext http) =>
        {
            if (RequireBoard(http) is { } forbid) return forbid;

            if (string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrWhiteSpace(request.FullName))
            {
                return Results.BadRequest(new { errorCode = "user.invalid", message = "Username and full name are required." });
            }

            long? institutionId = null;
            if (request.InstitutionPublicId is { } pid)
            {
                var inst = await db.Set<Institution>().IgnoreQueryFilters().FirstOrDefaultAsync(i => i.PublicId == pid);
                if (inst is null) return Results.NotFound(new { errorCode = "institution.not_found" });
                institutionId = inst.Id;
            }

            var user = new AppUser
            {
                UserName = request.UserName.Trim(),
                Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
                EmailConfirmed = true,
                FullName = request.FullName.Trim(),
                Designation = string.IsNullOrWhiteSpace(request.Designation) ? null : request.Designation.Trim(),
                InstitutionId = institutionId,
                Status = UserStatus.Active,
                CreatedAtUtc = clock.UtcNow,
            };

            var created = await users.CreateAsync(user, request.Password);
            if (!created.Succeeded)
            {
                return Results.BadRequest(new { errorCode = "user.create_failed", message = string.Join(" ", created.Errors.Select(e => e.Description)) });
            }

            audit.Write("user.created", nameof(AppUser), user.Id.ToString(CultureInfo.InvariantCulture),
                after: new { user.UserName, user.FullName, user.Email, request.InstitutionPublicId });
            await db.SaveChangesAsync();
            return Results.Created($"/api/v1/users/{user.Id}", new { id = user.Id, userName = user.UserName });
        }).RequireAuthorization(Policy.Permission(Permissions.UsersManage));

        app.MapPost("/api/v1/users/{id:long}/roles", async (
            long id, AssignRoleRequest request, AppDbContext db, UserManager<AppUser> users, IClock clock, IAuditWriter audit, HttpContext http) =>
        {
            if (RequireBoard(http) is { } forbid) return forbid;

            var user = await users.FindByIdAsync(id.ToString(CultureInfo.InvariantCulture));
            if (user is null) return Results.NotFound(new { errorCode = "user.not_found" });

            var role = await db.Set<SecurityRole>().FirstOrDefaultAsync(r => r.PublicId == request.RolePublicId);
            if (role is null) return Results.NotFound(new { errorCode = "role.not_found" });

            if (!Enum.TryParse<ScopeType>(request.ScopeType, ignoreCase: true, out var scope)
                || scope is not (ScopeType.Board or ScopeType.Institution))
            {
                return Results.BadRequest(new { errorCode = "scope.invalid", message = "Scope must be Board or Institution." });
            }

            long? scopeId = null;
            if (scope == ScopeType.Institution)
            {
                if (request.InstitutionPublicId is not { } pid)
                {
                    return Results.BadRequest(new { errorCode = "scope.institution_required", message = "An institution is required for Institution scope." });
                }
                var inst = await db.Set<Institution>().IgnoreQueryFilters().FirstOrDefaultAsync(i => i.PublicId == pid);
                if (inst is null) return Results.NotFound(new { errorCode = "institution.not_found" });
                scopeId = inst.Id;
            }

            var dup = await db.Set<UserRoleAssignment>()
                .AnyAsync(a => a.UserId == id && a.RoleId == role.Id && a.ScopeType == scope && a.ScopeId == scopeId && a.ValidTo == null);
            if (dup) return Results.Conflict(new { errorCode = "assignment.exists", message = "That role is already assigned at this scope." });

            var assignment = new UserRoleAssignment
            {
                UserId = id,
                RoleId = role.Id,
                ScopeType = scope,
                ScopeId = scopeId,
                ValidFrom = clock.UtcNow,
            };
            db.Set<UserRoleAssignment>().Add(assignment);
            audit.Write("user.role_assigned", nameof(UserRoleAssignment), assignment.PublicId.ToString(),
                after: new { userId = id, role.Code, scope = scope.ToString(), request.InstitutionPublicId });
            await db.SaveChangesAsync();
            return Results.Created($"/api/v1/users/{id}/roles/{assignment.PublicId}", new { publicId = assignment.PublicId });
        }).RequireAuthorization(Policy.Permission(Permissions.UsersManage));

        app.MapDelete("/api/v1/users/{id:long}/roles/{assignmentPublicId:guid}", async (
            long id, Guid assignmentPublicId, AppDbContext db, IAuditWriter audit, HttpContext http) =>
        {
            if (RequireBoard(http) is { } forbid) return forbid;

            var assignment = await db.Set<UserRoleAssignment>().FirstOrDefaultAsync(a => a.PublicId == assignmentPublicId && a.UserId == id);
            if (assignment is null) return Results.NotFound(new { errorCode = "assignment.not_found" });

            db.Set<UserRoleAssignment>().Remove(assignment);
            audit.Write("user.role_revoked", nameof(UserRoleAssignment), assignment.PublicId.ToString(), after: new { userId = id });
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(Policy.Permission(Permissions.UsersManage));

        app.MapPost("/api/v1/users/{id:long}/status", async (
            long id, SetUserStatusRequest request, AppDbContext db, UserManager<AppUser> users, IAuditWriter audit, HttpContext http) =>
        {
            if (RequireBoard(http) is { } forbid) return forbid;

            if (!Enum.TryParse<UserStatus>(request.Status, ignoreCase: true, out var status))
            {
                return Results.BadRequest(new { errorCode = "status.invalid", message = "Status must be Active, Disabled, Locked or Suspended." });
            }

            var user = await users.FindByIdAsync(id.ToString(CultureInfo.InvariantCulture));
            if (user is null) return Results.NotFound(new { errorCode = "user.not_found" });

            user.Status = status;
            var updated = await users.UpdateAsync(user);
            if (!updated.Succeeded)
            {
                return Results.BadRequest(new { errorCode = "user.update_failed", message = string.Join(" ", updated.Errors.Select(e => e.Description)) });
            }

            audit.Write("user.status_changed", nameof(AppUser), id.ToString(CultureInfo.InvariantCulture), after: new { status = status.ToString() });
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(Policy.Permission(Permissions.UsersManage));
    }
}
