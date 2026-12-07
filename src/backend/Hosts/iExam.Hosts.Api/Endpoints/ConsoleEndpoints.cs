using System.Security.Claims;
using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Identity;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Examinations.Domain;
using iExam.Modules.Identity.Application;
using iExam.Modules.Organization.Domain;
using iExam.Modules.Registration.Domain;
using iExam.SharedKernel.Time;
using iExam.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

// --- Request contracts for the Super Admin (platform) console. ---
public sealed record ConsolePasswordRequest(string UserName, string Password);
public sealed record ConsoleMfaTicketRequest(string Ticket);
public sealed record ConsoleMfaCodeRequest(string Ticket, string Code);
public sealed record CreateAdminRequest(string UserName, string Email, string FullName, string Password, string StepUpCode);
public sealed record AdminStatusRequest(string Status, string? Reason, string StepUpCode);
public sealed record InstitutionStatusRequest(string Status, string? Reason);

/// <summary>
/// The Super Admin (platform) console surface, served under <c>/api/console</c> on its own cookie scheme
/// (<see cref="AuthSchemes.PlatformAdmin"/>) and principal claim (<c>iexam:platform</c>). A platform admin
/// sits above every tenant: sign-in requires a password and a mandatory TOTP second factor (the
/// <see cref="PlatformAdmin"/> store is outside ASP.NET Identity, so it uses the self-contained
/// <see cref="Totp"/>). Sensitive admin mutations are re-confirmed with a step-up TOTP from the acting admin,
/// and every mutation is written to the tamper-evident audit trail as <see cref="ActorType.Platform"/>.
/// </summary>
public static class ConsoleEndpoints
{
    private const string Issuer = "iExam Console";
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);

    public static void MapConsoleEndpoints(this IEndpointRouteBuilder app)
    {
        MapAuth(app);
        MapAdmins(app);
        MapOverview(app);
        MapInstitutions(app);
        MapAudit(app);
    }

    /// <summary>Policy for every authenticated console route: platform cookie scheme + the platform claim.</summary>
    private static TBuilder RequirePlatform<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder
        => (TBuilder)builder.RequireAuthorization(p => p
            .AddAuthenticationSchemes(AuthSchemes.PlatformAdmin)
            .RequireAuthenticatedUser()
            .RequireClaim(PlatformClaims.Platform, "1"));

    // ------------------------------------------------------------------ auth

    private static void MapAuth(IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/console/auth");

        // Step one: password. On success, hand back a short-lived ticket for the mandatory second factor —
        // no cookie is issued yet. An admin who has never enrolled is routed to setup first.
        auth.MapPost("/login", async (
            ConsolePasswordRequest request, AppDbContext db, IPasswordHasher<PlatformAdmin> hasher,
            PlatformLoginTicketService tickets, IClock clock, CancellationToken ct) =>
        {
            var admin = await db.PlatformAdmins.FirstOrDefaultAsync(a => a.UserName == request.UserName, ct);
            if (admin is null || admin.Status != PlatformAdminStatus.Active)
            {
                return Results.Problem("Invalid credentials.", statusCode: StatusCodes.Status401Unauthorized);
            }

            if (admin.LockoutEndUtc is { } until && until > clock.UtcNow)
            {
                return Results.Problem("Account locked. Try again later.", statusCode: StatusCodes.Status423Locked);
            }

            if (hasher.VerifyHashedPassword(admin, admin.PasswordHash ?? string.Empty, request.Password)
                == PasswordVerificationResult.Failed)
            {
                await RegisterFailureAsync(db, admin, clock, ct);
                return Results.Problem("Invalid credentials.", statusCode: StatusCodes.Status401Unauthorized);
            }

            // Password good: clear any failure state and move to the second factor.
            admin.AccessFailedCount = 0;
            admin.LockoutEndUtc = null;
            await db.SaveChangesAsync(ct);

            var status = admin.MfaEnabled && !string.IsNullOrEmpty(admin.AuthenticatorKey)
                ? "mfa_required"
                : "mfa_setup_required";
            return Results.Ok(new { status, ticket = tickets.Issue(admin.Id) });
        }).RequireRateLimiting(RateLimiting.LoginPolicy);

        // First-time enrolment (MFA is mandatory): reveal a freshly generated shared key. Gated by the login
        // ticket, not a cookie. The key is persisted now so /enable can verify the confirming code against it.
        auth.MapPost("/mfa/setup", async (
            ConsoleMfaTicketRequest request, AppDbContext db, PlatformLoginTicketService tickets, CancellationToken ct) =>
        {
            var admin = await ResolveAsync(db, tickets, request.Ticket, ct);
            if (admin is null)
            {
                return TicketExpired();
            }

            if (admin.MfaEnabled && !string.IsNullOrEmpty(admin.AuthenticatorKey))
            {
                return Results.Problem("Two-factor authentication is already set up.", statusCode: StatusCodes.Status409Conflict);
            }

            admin.AuthenticatorKey = Totp.GenerateKey();
            await db.SaveChangesAsync(ct);

            return Results.Ok(new
            {
                sharedKey = Totp.FormatKeyForDisplay(admin.AuthenticatorKey),
                authenticatorUri = Totp.BuildOtpauthUri(Issuer, admin.UserName, admin.AuthenticatorKey),
                ticket = tickets.Issue(admin.Id),
            });
        }).RequireRateLimiting(RateLimiting.LoginPolicy);

        // Confirm enrolment: the first valid TOTP enables MFA and signs the admin in.
        auth.MapPost("/mfa/enable", async (
            ConsoleMfaCodeRequest request, AppDbContext db, PlatformLoginTicketService tickets,
            IAuditWriter audit, IClock clock, HttpContext http, CancellationToken ct) =>
        {
            var admin = await ResolveAsync(db, tickets, request.Ticket, ct);
            if (admin is null)
            {
                return TicketExpired();
            }

            if (admin.MfaEnabled || string.IsNullOrEmpty(admin.AuthenticatorKey))
            {
                return Results.Problem("Start the sign-in again.", statusCode: StatusCodes.Status401Unauthorized);
            }

            if (!Totp.Verify(admin.AuthenticatorKey, request.Code, clock.UtcNow))
            {
                return Results.Problem("That code is not valid. Check your authenticator app and try again.", statusCode: StatusCodes.Status400BadRequest);
            }

            admin.MfaEnabled = true;
            await SignInAsync(http, admin, clock);
            audit.Write("platform_admin.mfa_enabled", nameof(PlatformAdmin), admin.PublicId.ToString());
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { status = "ok" });
        }).RequireRateLimiting(RateLimiting.LoginPolicy);

        // Step two for an already-enrolled admin: verify the TOTP, then grant the cookie.
        auth.MapPost("/mfa/verify", async (
            ConsoleMfaCodeRequest request, AppDbContext db, PlatformLoginTicketService tickets,
            IClock clock, HttpContext http, CancellationToken ct) =>
        {
            var admin = await ResolveAsync(db, tickets, request.Ticket, ct);
            if (admin is null)
            {
                return TicketExpired();
            }

            if (!admin.MfaEnabled || string.IsNullOrEmpty(admin.AuthenticatorKey))
            {
                return Results.Problem("Start the sign-in again.", statusCode: StatusCodes.Status401Unauthorized);
            }

            if (admin.LockoutEndUtc is { } until && until > clock.UtcNow)
            {
                return Results.Problem("Account locked. Try again later.", statusCode: StatusCodes.Status423Locked);
            }

            if (!Totp.Verify(admin.AuthenticatorKey, request.Code, clock.UtcNow))
            {
                await RegisterFailureAsync(db, admin, clock, ct);
                return Results.Problem("That code is not valid.", statusCode: StatusCodes.Status401Unauthorized);
            }

            admin.AccessFailedCount = 0;
            admin.LockoutEndUtc = null;
            await SignInAsync(http, admin, clock);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { status = "ok" });
        }).RequireRateLimiting(RateLimiting.LoginPolicy);

        auth.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(AuthSchemes.PlatformAdmin);
            return Results.NoContent();
        }).RequirePlatform();

        auth.MapGet("/me", async (HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var id = CurrentAdminId(http);
            var admin = id is null ? null : await db.PlatformAdmins.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
            return admin is null
                ? Results.Unauthorized()
                : Results.Ok(new
                {
                    admin.PublicId, admin.UserName, admin.Email, admin.FullName,
                    admin.IsBreakGlass, admin.MfaEnabled, admin.LastLoginAtUtc,
                });
        }).RequirePlatform();
    }

    // ---------------------------------------------------------------- admins

    private static void MapAdmins(IEndpointRouteBuilder app)
    {
        var admins = app.MapGroup("/api/console/admins").RequirePlatform();

        admins.MapGet("/", async (AppDbContext db, CancellationToken ct) =>
        {
            var rows = await db.PlatformAdmins.AsNoTracking()
                .OrderBy(a => a.UserName)
                .Select(a => new
                {
                    a.PublicId, a.UserName, a.Email, a.FullName,
                    Status = a.Status.ToString(), a.MfaEnabled, a.IsBreakGlass,
                    a.LastLoginAtUtc, a.CreatedAtUtc,
                })
                .ToListAsync(ct);
            return Results.Ok(rows);
        });

        // Create a new platform admin. Sensitive: the acting admin re-confirms with their own live TOTP
        // (step-up). The new admin starts without MFA and must enrol at first sign-in.
        admins.MapPost("/", async (
            CreateAdminRequest request, AppDbContext db, IPasswordHasher<PlatformAdmin> hasher,
            IAuditWriter audit, IClock clock, HttpContext http, CancellationToken ct) =>
        {
            var actor = await StepUpAsync(db, http, request.StepUpCode, clock, ct);
            if (actor is null)
            {
                return StepUpFailed();
            }

            var userName = request.UserName?.Trim() ?? string.Empty;
            var email = request.Email?.Trim() ?? string.Empty;
            if (userName.Length == 0 || email.Length == 0 || string.IsNullOrWhiteSpace(request.Password))
            {
                return Results.Problem("Username, email and password are required.", statusCode: StatusCodes.Status400BadRequest);
            }

            if (await db.PlatformAdmins.AnyAsync(a => a.UserName == userName, ct))
            {
                return Results.Problem("An administrator with that username already exists.", statusCode: StatusCodes.Status409Conflict);
            }

            var admin = new PlatformAdmin
            {
                UserName = userName,
                Email = email,
                FullName = request.FullName?.Trim() ?? string.Empty,
                Status = PlatformAdminStatus.Active,
                MfaEnabled = false,
                CreatedAtUtc = clock.UtcNow,
                CreatedByAdminId = actor.Id,
            };
            admin.PasswordHash = hasher.HashPassword(admin, request.Password);
            db.PlatformAdmins.Add(admin);

            audit.Write("platform_admin.created", nameof(PlatformAdmin), admin.PublicId.ToString(),
                after: new { admin.UserName, admin.Email, admin.FullName });
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { admin.PublicId, admin.UserName, admin.Email, admin.FullName, Status = admin.Status.ToString() });
        });

        // Enable/disable an admin. Step-up re-confirmed. The last active, non-break-glass admin cannot be
        // disabled, so the platform can never lock itself out.
        admins.MapPost("/{publicId:guid}/status", async (
            Guid publicId, AdminStatusRequest request, AppDbContext db,
            IAuditWriter audit, IClock clock, HttpContext http, CancellationToken ct) =>
        {
            var actor = await StepUpAsync(db, http, request.StepUpCode, clock, ct);
            if (actor is null)
            {
                return StepUpFailed();
            }

            if (!Enum.TryParse<PlatformAdminStatus>(request.Status, ignoreCase: true, out var target))
            {
                return Results.Problem("Unknown status.", statusCode: StatusCodes.Status400BadRequest);
            }

            var admin = await db.PlatformAdmins.FirstOrDefaultAsync(a => a.PublicId == publicId, ct);
            if (admin is null)
            {
                return Results.NotFound();
            }

            if (target == PlatformAdminStatus.Disabled && admin.Status == PlatformAdminStatus.Active)
            {
                var otherActive = await db.PlatformAdmins
                    .CountAsync(a => a.Id != admin.Id && a.Status == PlatformAdminStatus.Active, ct);
                if (otherActive == 0)
                {
                    return Results.Problem("Cannot disable the last active administrator.", statusCode: StatusCodes.Status409Conflict);
                }
            }

            var before = new { Status = admin.Status.ToString() };
            admin.Status = target;
            audit.Write("platform_admin.status_changed", nameof(PlatformAdmin), admin.PublicId.ToString(),
                before: before, after: new { Status = target.ToString() }, reason: request.Reason);
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { admin.PublicId, Status = admin.Status.ToString() });
        });
    }

    // -------------------------------------------------------------- overview

    private static void MapOverview(IEndpointRouteBuilder app)
    {
        // Platform-wide counts. The platform principal resolves as board scope, so tenant filters/RLS reveal
        // every institution's data here.
        app.MapGet("/api/console/overview", async (AppDbContext db, CancellationToken ct) =>
        {
            var institutions = db.Set<Institution>().AsNoTracking();
            return Results.Ok(new
            {
                institutions = new
                {
                    total = await institutions.CountAsync(ct),
                    active = await institutions.CountAsync(i => i.Status == InstitutionStatus.Active, ct),
                    suspended = await institutions.CountAsync(i => i.Status == InstitutionStatus.Suspended, ct),
                },
                examinations = await db.Set<Examination>().AsNoTracking().CountAsync(ct),
                students = await db.Set<Student>().AsNoTracking().CountAsync(ct),
                administrators = await db.PlatformAdmins.AsNoTracking().CountAsync(a => a.Status == PlatformAdminStatus.Active, ct),
            });
        }).RequirePlatform();
    }

    // ---------------------------------------------------------- institutions

    private static void MapInstitutions(IEndpointRouteBuilder app)
    {
        var inst = app.MapGroup("/api/console/institutions").RequirePlatform();

        inst.MapGet("/", async (AppDbContext db, CancellationToken ct) =>
        {
            var rows = await db.Set<Institution>().AsNoTracking()
                .OrderBy(i => i.Code)
                .Select(i => new
                {
                    i.PublicId, i.Code, i.Name, Status = i.Status.ToString(),
                    i.ContactEmail, i.ContactPhone, CampusCount = i.Campuses.Count, i.CreatedAtUtc,
                })
                .ToListAsync(ct);
            return Results.Ok(rows);
        });

        // Platform-level suspend/reinstate of an institution across all tenants.
        inst.MapPost("/{publicId:guid}/status", async (
            Guid publicId, InstitutionStatusRequest request, AppDbContext db,
            IAuditWriter audit, CancellationToken ct) =>
        {
            if (!Enum.TryParse<InstitutionStatus>(request.Status, ignoreCase: true, out var target))
            {
                return Results.Problem("Unknown status.", statusCode: StatusCodes.Status400BadRequest);
            }

            var i = await db.Set<Institution>().FirstOrDefaultAsync(x => x.PublicId == publicId, ct);
            if (i is null)
            {
                return Results.NotFound();
            }

            var before = new { Status = i.Status.ToString() };
            i.Status = target;
            audit.Write("institution.status_changed", nameof(Institution), i.PublicId.ToString(),
                before: before, after: new { Status = target.ToString() }, reason: request.Reason);
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { i.PublicId, Status = i.Status.ToString() });
        });
    }

    // ----------------------------------------------------------------- audit

    private static void MapAudit(IEndpointRouteBuilder app)
    {
        var audit = app.MapGroup("/api/console/audit").RequirePlatform();

        // Platform-wide audit list (board scope → every tenant's rows), metadata only.
        audit.MapGet("/", async (
            string? entityType, string? action, long? institutionId,
            DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int? skip, int? take,
            AppDbContext db, CancellationToken ct) =>
        {
            var query = db.Set<AuditLogEntry>().AsNoTracking().AsQueryable();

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
                    a.Action, a.EntityType, a.EntityPublicId, a.Reason,
                    HasDetail = a.BeforeJson != null || a.AfterJson != null,
                })
                .ToListAsync(ct);

            return Results.Ok(rows);
        });

        audit.MapGet("/{id:long}", async (long id, AppDbContext db, CancellationToken ct) =>
        {
            var a = await db.Set<AuditLogEntry>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            return a is null
                ? Results.NotFound()
                : Results.Ok(new
                {
                    a.Id, a.OccurredAtUtc, a.ActorType, a.ActorId, a.ActorRole, a.InstitutionId,
                    a.Action, a.EntityType, a.EntityPublicId, a.Reason, a.BeforeJson, a.AfterJson,
                    a.IpAddress, a.UserAgent, a.CorrelationId, a.PrevHash, a.Hash,
                });
        });

        // Re-walk the tamper-evident chain and report the first break, if any. Bounded by an optional date
        // range; capped so a single check can never load an unbounded history.
        audit.MapGet("/verify", async (
            DateTimeOffset? fromUtc, DateTimeOffset? toUtc, AppDbContext db, CancellationToken ct) =>
        {
            var query = db.Set<AuditLogEntry>().AsNoTracking().AsQueryable();
            if (fromUtc is not null)
            {
                query = query.Where(a => a.OccurredAtUtc >= fromUtc);
            }

            if (toUtc is not null)
            {
                query = query.Where(a => a.OccurredAtUtc <= toUtc);
            }

            const int Cap = 10_000;
            var entries = await query.OrderBy(a => a.Id).Take(Cap + 1).ToListAsync(ct);
            var truncated = entries.Count > Cap;
            if (truncated)
            {
                entries.RemoveAt(entries.Count - 1);
            }

            var result = AuditIntegrity.Verify(entries);
            return Results.Ok(new
            {
                result.Intact, result.Checked, result.BrokenAtId, result.Kind, result.Detail, truncated,
            });
        });
    }

    // --------------------------------------------------------------- helpers

    private static async Task<PlatformAdmin?> ResolveAsync(
        AppDbContext db, PlatformLoginTicketService tickets, string? ticket, CancellationToken ct)
    {
        var id = tickets.Resolve(ticket);
        if (id is null)
        {
            return null;
        }

        var admin = await db.PlatformAdmins.FirstOrDefaultAsync(a => a.Id == id, ct);
        return admin is { Status: PlatformAdminStatus.Active } ? admin : null;
    }

    // Re-confirms the acting (signed-in) admin with a live TOTP code before a sensitive mutation.
    private static async Task<PlatformAdmin?> StepUpAsync(
        AppDbContext db, HttpContext http, string? code, IClock clock, CancellationToken ct)
    {
        var id = CurrentAdminId(http);
        if (id is null)
        {
            return null;
        }

        var admin = await db.PlatformAdmins.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (admin is not { Status: PlatformAdminStatus.Active } || !admin.MfaEnabled)
        {
            return null;
        }

        return Totp.Verify(admin.AuthenticatorKey, code, clock.UtcNow) ? admin : null;
    }

    private static async Task RegisterFailureAsync(AppDbContext db, PlatformAdmin admin, IClock clock, CancellationToken ct)
    {
        admin.AccessFailedCount++;
        if (admin.AccessFailedCount >= MaxFailedAttempts)
        {
            admin.LockoutEndUtc = clock.UtcNow.Add(LockoutWindow);
            admin.AccessFailedCount = 0;
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task SignInAsync(HttpContext http, PlatformAdmin admin, IClock clock)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, admin.UserName),
            new Claim(PlatformClaims.Platform, "1"),
        ], AuthSchemes.PlatformAdmin);

        await http.SignInAsync(AuthSchemes.PlatformAdmin, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });

        admin.LastLoginAtUtc = clock.UtcNow;
    }

    private static long? CurrentAdminId(HttpContext http)
        => long.TryParse(
            http.User.FindFirstValue(ClaimTypes.NameIdentifier),
            System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    private static IResult TicketExpired()
        => Results.Problem("Your sign-in session expired. Please start again.", statusCode: StatusCodes.Status401Unauthorized);

    private static IResult StepUpFailed()
        => Results.Problem("Step-up verification failed. Enter your current authenticator code.", statusCode: StatusCodes.Status403Forbidden);
}

/// <summary>Claim type shared by the console sign-in and the platform authorization policy.</summary>
internal static class PlatformClaims
{
    public const string Platform = "iexam:platform";
}
