using System.Security.Cryptography;
using iExam.Infrastructure.Identity;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.Identity.Domain;
using iExam.SharedKernel.Time;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace iExam.Modules.Identity;

/// <summary>
/// Idempotently seeds the permission catalogue, the default system roles, and the initial Board Administrator
/// and Super Admin accounts. Credentials come from configuration/secrets (never hard-coded); in Development a
/// random password is generated and logged if none is supplied.
/// </summary>
public sealed class DatabaseSeeder(
    AppDbContext db,
    UserManager<AppUser> userManager,
    IPasswordHasher<PlatformAdmin> platformHasher,
    IConfiguration configuration,
    IClock clock,
    ILogger<DatabaseSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedPermissionsAsync(ct);
        await SeedRolesAsync(ct);
        await db.SaveChangesAsync(ct);
        await SeedBoardAdminAsync(ct);
        await SeedSuperAdminAsync(ct);
    }

    private async Task SeedPermissionsAsync(CancellationToken ct)
    {
        var existing = await db.Set<Permission>().Select(p => p.Code).ToListAsync(ct);
        var toAdd = Permissions.All.Except(existing, StringComparer.Ordinal).ToList();
        foreach (var code in toAdd)
        {
            db.Set<Permission>().Add(new Permission
            {
                Code = code,
                Module = code.Split('.', 2)[0],
                Description = null
            });
        }

        if (toAdd.Count > 0)
        {
            logger.LogInformation("Seeded {Count} permissions.", toAdd.Count);
        }
    }

    private async Task SeedRolesAsync(CancellationToken ct)
    {
        foreach (var def in DefaultRoles.All)
        {
            var role = await db.Set<SecurityRole>()
                .Include(r => r.Permissions)
                .FirstOrDefaultAsync(r => r.Code == def.Code, ct);

            if (role is null)
            {
                role = new SecurityRole
                {
                    Code = def.Code,
                    Name = def.Name,
                    Level = def.Level,
                    IsSystem = true
                };
                db.Set<SecurityRole>().Add(role);
            }

            // Ensure the role's permission set matches the catalogue definition (adds missing only; never
            // removes Board-added extras automatically).
            var have = role.Permissions.Select(p => p.PermissionCode).ToHashSet(StringComparer.Ordinal);
            foreach (var code in def.Permissions.Where(code => !have.Contains(code)))
            {
                role.Permissions.Add(new RolePermission { PermissionCode = code });
            }
        }
    }

    private async Task SeedBoardAdminAsync(CancellationToken ct)
    {
        const string userName = "boardadmin";
        if (await userManager.FindByNameAsync(userName) is not null)
        {
            return;
        }

        var email = configuration["Seed:BoardAdmin:Email"] ?? "boardadmin@iexam.local";
        var password = configuration["Seed:BoardAdmin:Password"] ?? GenerateDevPassword("Board Administrator");

        var user = new AppUser
        {
            UserName = userName,
            Email = email,
            EmailConfirmed = true,
            FullName = "Board Administrator",
            MfaRequired = true,
            CreatedAtUtc = clock.UtcNow,
            Status = UserStatus.Active
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Failed to seed Board Administrator: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        var role = await db.Set<SecurityRole>().FirstAsync(r => r.Code == DefaultRoles.BoardAdministrator, ct);
        db.Set<UserRoleAssignment>().Add(new UserRoleAssignment
        {
            UserId = user.Id,
            RoleId = role.Id,
            ScopeType = ScopeType.Board,
            ScopeId = null,
            ValidFrom = clock.UtcNow
        });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded Board Administrator '{UserName}'.", userName);
    }

    private async Task SeedSuperAdminAsync(CancellationToken ct)
    {
        const string userName = "superadmin";
        if (await db.PlatformAdmins.AnyAsync(a => a.UserName == userName, ct))
        {
            return;
        }

        var email = configuration["Seed:SuperAdmin:Email"] ?? "superadmin@iexam.local";
        var password = configuration["Seed:SuperAdmin:Password"] ?? GenerateDevPassword("Super Admin");

        var admin = new PlatformAdmin
        {
            UserName = userName,
            Email = email,
            FullName = "Super Administrator",
            MfaEnabled = false, // enforced on first login in a later phase
            Status = PlatformAdminStatus.Active,
            CreatedAtUtc = clock.UtcNow
        };
        admin.PasswordHash = platformHasher.HashPassword(admin, password);
        db.PlatformAdmins.Add(admin);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded Super Admin '{UserName}'.", userName);
    }

    private string GenerateDevPassword(string who)
    {
        // Development convenience only: production supplies credentials via configuration/secrets.
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
        var password = "Ix1!" + raw.Replace('+', 'a').Replace('/', 'b').Replace('=', 'c');
        logger.LogWarning("No configured password for {Who}; generated a development password: {Password}", who, password);
        return password;
    }
}
