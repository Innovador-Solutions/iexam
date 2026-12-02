using System.Security.Claims;
using iExam.Infrastructure.Identity;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Identity.Authorization;
using iExam.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record StaffLoginRequest(string UserName, string Password);
public sealed record ConsoleLoginRequest(string UserName, string Password);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var staff = app.MapGroup("/api/v1/auth");

        // Staff / institution sign-in. (MFA enforcement for Board roles is added in a later phase.)
        staff.MapPost("/login", async (
            StaffLoginRequest request, UserManager<AppUser> users, UserAuthorizationService authz,
            HttpContext http) =>
        {
            var user = await users.FindByNameAsync(request.UserName);
            if (user is null || user.Status != UserStatus.Active)
            {
                return Results.Problem("Invalid credentials.", statusCode: StatusCodes.Status401Unauthorized);
            }

            if (await users.IsLockedOutAsync(user))
            {
                return Results.Problem("Account locked.", statusCode: StatusCodes.Status423Locked);
            }

            if (!await users.CheckPasswordAsync(user, request.Password))
            {
                await users.AccessFailedAsync(user);
                return Results.Problem("Invalid credentials.", statusCode: StatusCodes.Status401Unauthorized);
            }

            await users.ResetAccessFailedCountAsync(user);

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new(ClaimTypes.Name, user.UserName!),
            };
            claims.AddRange(await authz.BuildClaimsAsync(user.Id));

            var identity = new ClaimsIdentity(claims, AuthSchemes.Staff);
            await http.SignInAsync(AuthSchemes.Staff, new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = false });
            return Results.NoContent();
        }).RequireRateLimiting(RateLimiting.LoginPolicy);

        staff.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(AuthSchemes.Staff);
            return Results.NoContent();
        }).RequireAuthorization();

        staff.MapGet("/me", (HttpContext http) =>
        {
            var u = http.User;
            return Results.Ok(new
            {
                userId = u.FindFirstValue(ClaimTypes.NameIdentifier),
                name = u.Identity?.Name,
                boardScope = u.HasClaim(AuthorizationClaims.BoardScope, "1"),
                institutions = u.FindAll(AuthorizationClaims.Institution).Select(c => c.Value),
                permissions = u.FindAll(AuthorizationClaims.Permission).Select(c => c.Value),
            });
        }).RequireAuthorization();

        // --- Separate Super Admin console sign-in (separate store + scheme). ---
        var console = app.MapGroup("/api/console/auth");
        console.MapPost("/login", async (
            ConsoleLoginRequest request, AppDbContext db, IPasswordHasher<PlatformAdmin> hasher, HttpContext http) =>
        {
            var admin = await db.PlatformAdmins.FirstOrDefaultAsync(a => a.UserName == request.UserName);
            if (admin is null || admin.Status != PlatformAdminStatus.Active
                || hasher.VerifyHashedPassword(admin, admin.PasswordHash ?? string.Empty, request.Password)
                    == PasswordVerificationResult.Failed)
            {
                return Results.Problem("Invalid credentials.", statusCode: StatusCodes.Status401Unauthorized);
            }

            // NOTE: Super Admin MFA is mandatory and enforced in a later phase before granting the cookie.
            var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, admin.UserName),
                new Claim("iexam:platform", "1"),
            ], AuthSchemes.PlatformAdmin);
            await http.SignInAsync(AuthSchemes.PlatformAdmin, new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = false });
            return Results.NoContent();
        }).RequireRateLimiting(RateLimiting.LoginPolicy);
    }
}
