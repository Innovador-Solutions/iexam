using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using iExam.Infrastructure.Identity;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Identity.Application;
using iExam.Modules.Identity.Authorization;
using iExam.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record StaffLoginRequest(string UserName, string Password);
public sealed record MfaVerifyRequest(string Ticket, string Code);
public sealed record MfaSetupRequest(string Ticket);
public sealed record MfaEnableRequest(string Ticket, string Code);
public sealed record ConsoleLoginRequest(string UserName, string Password);

public static class AuthEndpoints
{
    private const string Issuer = "iExam";

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var staff = app.MapGroup("/api/v1/auth");

        // Staff / institution sign-in. Password is step one; a user with MFA required or already enrolled
        // must then pass a second factor (see /auth/mfa/*). Only then is the session cookie granted.
        staff.MapPost("/login", async (
            StaffLoginRequest request, UserManager<AppUser> users, UserAuthorizationService authz,
            MfaTicketService tickets, HttpContext http) =>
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

            var enrolled = await users.GetTwoFactorEnabledAsync(user);
            if (user.MfaRequired || enrolled)
            {
                // Password accepted; hand back a short-lived ticket for the second factor. No cookie yet.
                var status = enrolled ? "mfa_required" : "mfa_setup_required";
                return Results.Ok(new { status, ticket = tickets.Issue(user.Id) });
            }

            await SignInStaffAsync(http, users, authz, user);
            return Results.Ok(new { status = "ok" });
        }).RequireRateLimiting(RateLimiting.LoginPolicy);

        // Second factor for an already-enrolled user: verify a TOTP code or a recovery code, then grant the cookie.
        staff.MapPost("/mfa/verify", async (
            MfaVerifyRequest request, UserManager<AppUser> users, UserAuthorizationService authz,
            MfaTicketService tickets, HttpContext http) =>
        {
            var userId = tickets.Resolve(request.Ticket);
            if (userId is null)
            {
                return Results.Problem("Your sign-in session expired. Please start again.", statusCode: StatusCodes.Status401Unauthorized);
            }

            var user = await users.FindByIdAsync(userId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (user is null || user.Status != UserStatus.Active || !await users.GetTwoFactorEnabledAsync(user))
            {
                return Results.Problem("Invalid credentials.", statusCode: StatusCodes.Status401Unauthorized);
            }

            if (!await VerifySecondFactorAsync(users, user, request.Code))
            {
                await users.AccessFailedAsync(user);
                return Results.Problem("That code is not valid. Try again or use a recovery code.", statusCode: StatusCodes.Status401Unauthorized);
            }

            await users.ResetAccessFailedCountAsync(user);
            await SignInStaffAsync(http, users, authz, user);
            return Results.Ok(new { status = "ok" });
        }).RequireRateLimiting(RateLimiting.LoginPolicy);

        // First-time enrolment (MFA required but not yet set up): reveal the shared key so the user can add
        // iExam to their authenticator app. Gated by the login ticket, not a cookie.
        staff.MapPost("/mfa/setup", async (MfaSetupRequest request, UserManager<AppUser> users, MfaTicketService tickets) =>
        {
            var userId = tickets.Resolve(request.Ticket);
            if (userId is null)
            {
                return Results.Problem("Your sign-in session expired. Please start again.", statusCode: StatusCodes.Status401Unauthorized);
            }

            var user = await users.FindByIdAsync(userId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (user is null || user.Status != UserStatus.Active)
            {
                return Results.Problem("Invalid credentials.", statusCode: StatusCodes.Status401Unauthorized);
            }

            if (await users.GetTwoFactorEnabledAsync(user))
            {
                return Results.Problem("Two-factor authentication is already set up.", statusCode: StatusCodes.Status409Conflict);
            }

            var key = await users.GetAuthenticatorKeyAsync(user);
            if (string.IsNullOrEmpty(key))
            {
                await users.ResetAuthenticatorKeyAsync(user);
                key = await users.GetAuthenticatorKeyAsync(user);
            }

            return Results.Ok(new
            {
                sharedKey = FormatKey(key!),
                authenticatorUri = BuildAuthenticatorUri(user.UserName!, key!),
                ticket = tickets.Issue(user.Id),
            });
        }).RequireRateLimiting(RateLimiting.LoginPolicy);

        // Confirm enrolment: the first valid TOTP code enables 2FA, returns one-time recovery codes, and signs in.
        staff.MapPost("/mfa/enable", async (
            MfaEnableRequest request, UserManager<AppUser> users, UserAuthorizationService authz,
            MfaTicketService tickets, HttpContext http) =>
        {
            var userId = tickets.Resolve(request.Ticket);
            if (userId is null)
            {
                return Results.Problem("Your sign-in session expired. Please start again.", statusCode: StatusCodes.Status401Unauthorized);
            }

            var user = await users.FindByIdAsync(userId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (user is null || user.Status != UserStatus.Active || await users.GetTwoFactorEnabledAsync(user))
            {
                return Results.Problem("Invalid credentials.", statusCode: StatusCodes.Status401Unauthorized);
            }

            var valid = await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, request.Code);
            if (!valid)
            {
                return Results.Problem("That code is not valid. Check your authenticator app and try again.", statusCode: StatusCodes.Status400BadRequest);
            }

            await users.SetTwoFactorEnabledAsync(user, true);
            var recovery = (await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10))?.ToArray() ?? [];
            await SignInStaffAsync(http, users, authz, user);
            return Results.Ok(new { status = "ok", recoveryCodes = recovery });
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

            // NOTE: Super Admin MFA (its own AuthenticatorKey/MfaEnabled fields) is enforced with the Super
            // Admin SPA; the staff console MFA flow above is the reference pattern.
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

    private static async Task SignInStaffAsync(HttpContext http, UserManager<AppUser> users, UserAuthorizationService authz, AppUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.UserName!),
        };
        claims.AddRange(await authz.BuildClaimsAsync(user.Id));

        var identity = new ClaimsIdentity(claims, AuthSchemes.Staff);
        await http.SignInAsync(AuthSchemes.Staff, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });

        user.LastLoginAtUtc = DateTimeOffset.UtcNow;
        await users.UpdateAsync(user);
    }

    // Accept a 6-digit TOTP from the authenticator app, or fall back to a one-time recovery code.
    private static async Task<bool> VerifySecondFactorAsync(UserManager<AppUser> users, AppUser user, string code)
    {
        var trimmed = (code ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        var totp = trimmed.Replace(" ", string.Empty, StringComparison.Ordinal);
        if (await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, totp))
        {
            return true;
        }

        var recovery = trimmed.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        var redeem = await users.RedeemTwoFactorRecoveryCodeAsync(user, recovery);
        return redeem.Succeeded;
    }

    // Groups the base32 key into 4-char blocks for easier manual entry.
    private static string FormatKey(string key)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < key.Length; i += 4)
        {
            sb.Append(key.AsSpan(i, Math.Min(4, key.Length - i))).Append(' ');
        }

        return sb.ToString().Trim().ToLowerInvariant();
    }

    private static string BuildAuthenticatorUri(string userName, string key)
        => string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "otpauth://totp/{0}:{1}?secret={2}&issuer={0}&digits=6&period=30",
            UrlEncoder.Default.Encode(Issuer),
            UrlEncoder.Default.Encode(userName),
            key);
}
