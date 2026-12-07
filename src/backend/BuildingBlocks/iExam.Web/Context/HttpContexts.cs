using System.Globalization;
using System.Security.Claims;
using iExam.Infrastructure.Execution;
using iExam.Modules.Identity.Authorization;
using iExam.SharedKernel.Multitenancy;
using Microsoft.AspNetCore.Http;

namespace iExam.Web.Context;

/// <summary>Claim issued to a Super Admin (platform console) principal at sign-in; see AuthEndpoints.</summary>
internal static class PlatformPrincipal
{
    public const string Claim = "iexam:platform";
}

/// <summary>
/// Builds the request's <see cref="ITenantContext"/> from the authenticated principal's claims — issued
/// server-side at sign-in — so tenant scope can never be forged by the client.
/// </summary>
public sealed class HttpTenantContext : ITenantContext
{
    private readonly Lazy<(bool Board, HashSet<long> Institutions, HashSet<long> Campuses, long? Subject)> _resolved;

    public HttpTenantContext(IHttpContextAccessor accessor)
    {
        _resolved = new(() => Resolve(accessor.HttpContext?.User));
    }

    public bool IsBoardScope => _resolved.Value.Board;
    public IReadOnlySet<long> InstitutionIds => _resolved.Value.Institutions;
    public IReadOnlySet<long> CampusIds => _resolved.Value.Campuses;
    public bool IsCampusRestricted => _resolved.Value.Campuses.Count > 0;
    public long? SubjectId => _resolved.Value.Subject;

    private static (bool, HashSet<long>, HashSet<long>, long?) Resolve(ClaimsPrincipal? user)
    {
        var institutions = new HashSet<long>();
        var campuses = new HashSet<long>();
        if (user?.Identity is not { IsAuthenticated: true })
        {
            return (false, institutions, campuses, null);
        }

        // A Super Admin (platform console) sits above all tenants: it carries no institution claims, so it
        // resolves as board scope for data access. This satisfies both the EF global query filters and the
        // SQL RLS predicate (is_board = 1), letting the console read/write across every tenant. Its actor
        // type is still Platform (see HttpExecutionContext) so the audit trail records who really acted.
        var board = user.HasClaim(AuthorizationClaims.BoardScope, "1") || user.HasClaim(PlatformPrincipal.Claim, "1");
        foreach (var c in user.FindAll(AuthorizationClaims.Institution))
        {
            if (long.TryParse(c.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
            {
                institutions.Add(id);
            }
        }

        foreach (var c in user.FindAll(AuthorizationClaims.Campus))
        {
            if (long.TryParse(c.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
            {
                campuses.Add(id);
            }
        }

        long? subject = long.TryParse(
            user.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)
            ? s
            : null;

        return (board, institutions, campuses, subject);
    }
}

/// <summary>Builds the request's <see cref="IExecutionContext"/> for provenance/audit stamping.</summary>
public sealed class HttpExecutionContext(IHttpContextAccessor accessor) : IExecutionContext
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public long? ActorId => long.TryParse(
        User?.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
        ? id
        : null;

    public ActorType ActorType => User?.Identity is { IsAuthenticated: true }
        ? (User.HasClaim(PlatformPrincipal.Claim, "1") ? ActorType.Platform : ActorType.Staff)
        : ActorType.System;
    public string? ActorRole => User?.FindFirstValue(AuthorizationClaims.PrimaryRole);

    public long? InstitutionId => long.TryParse(
        User?.FindFirst(AuthorizationClaims.Institution)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
        ? id
        : null;

    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
    public string? UserAgent => accessor.HttpContext?.Request.Headers.UserAgent.ToString();
    public string CorrelationId => accessor.HttpContext?.TraceIdentifier ?? Guid.CreateVersion7().ToString("n");
}

/// <summary>Board-scoped context for the Migrator/seeder and background jobs (bypasses tenant filters/RLS).</summary>
public sealed class SystemTenantContext : ITenantContext
{
    public bool IsBoardScope => true;
    public IReadOnlySet<long> InstitutionIds { get; } = new HashSet<long>();
    public IReadOnlySet<long> CampusIds { get; } = new HashSet<long>();
    public bool IsCampusRestricted => false;
    public long? SubjectId => null;
}
