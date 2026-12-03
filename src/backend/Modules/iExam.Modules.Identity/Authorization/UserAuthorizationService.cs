using System.Globalization;
using System.Security.Claims;
using iExam.Infrastructure.Identity;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Identity.Domain;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Identity.Authorization;

/// <summary>
/// Computes a user's effective authority (permissions + tenant scope) from their active role assignments,
/// and materializes it as claims placed on the authenticated principal at sign-in. Resolving scope here —
/// server-side, from assignments — is what makes tenant isolation independent of any client-supplied id.
/// </summary>
public sealed class UserAuthorizationService(AppDbContext db, IClock clock)
{
    public async Task<IReadOnlyList<Claim>> BuildClaimsAsync(long userId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;

        var user = await db.Set<AppUser>().AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new InvalidOperationException($"User {userId} not found.");

        var assignments = await db.Set<UserRoleAssignment>().AsNoTracking()
            .Where(a => a.UserId == userId && a.ValidFrom <= now && (a.ValidTo == null || a.ValidTo > now))
            .ToListAsync(ct);

        var roleIds = assignments.Select(a => a.RoleId).Distinct().ToList();

        var roles = await db.Set<SecurityRole>().AsNoTracking()
            .Where(r => roleIds.Contains(r.Id))
            .Select(r => new { r.Id, r.Code, r.Level })
            .ToListAsync(ct);

        var permissions = await db.Set<RolePermission>().AsNoTracking()
            .Where(rp => roleIds.Contains(rp.RoleId))
            .Select(rp => rp.PermissionCode)
            .Distinct()
            .ToListAsync(ct);

        var claims = new List<Claim>();
        foreach (var permission in permissions)
        {
            claims.Add(new Claim(AuthorizationClaims.Permission, permission));
        }

        // Board scope if any assignment is at Board scope level.
        var isBoard = assignments.Any(a => a.ScopeType == ScopeType.Board);
        if (isBoard)
        {
            claims.Add(new Claim(AuthorizationClaims.BoardScope, "1"));
        }
        else
        {
            var institutionIds = new HashSet<long>();
            if (user.InstitutionId is { } home)
            {
                institutionIds.Add(home);
            }

            foreach (var a in assignments.Where(a => a.ScopeType == ScopeType.Institution && a.ScopeId is not null))
            {
                institutionIds.Add(a.ScopeId!.Value);
            }

            foreach (var id in institutionIds)
            {
                claims.Add(new Claim(AuthorizationClaims.Institution, id.ToString(CultureInfo.InvariantCulture)));
            }

            foreach (var a in assignments.Where(a => a.ScopeType == ScopeType.Campus && a.ScopeId is not null))
            {
                claims.Add(new Claim(AuthorizationClaims.Campus, a.ScopeId!.Value.ToString(CultureInfo.InvariantCulture)));
            }
        }

        var primaryRole = roles.FirstOrDefault()?.Code;
        if (primaryRole is not null)
        {
            claims.Add(new Claim(AuthorizationClaims.PrimaryRole, primaryRole));
        }

        return claims;
    }
}
