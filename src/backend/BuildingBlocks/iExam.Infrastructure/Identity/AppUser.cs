using Microsoft.AspNetCore.Identity;

namespace iExam.Infrastructure.Identity;

/// <summary>
/// A staff or institution user (Board administrators, setters, checkers, registrars, controllers, factotums).
/// Students and candidates do NOT use this store. Credential, lockout and MFA concerns are handled by
/// ASP.NET Core Identity; roles/permissions/scopes live in the Identity module's own tables.
/// </summary>
public sealed class AppUser : IdentityUser<long>
{
    /// <summary>Home institution; null for Board-level users.</summary>
    public long? InstitutionId { get; set; }

    public string FullName { get; set; } = string.Empty;
    public string? Designation { get; set; }
    public UserStatus Status { get; set; } = UserStatus.Active;
    public bool MfaRequired { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? LastLoginAtUtc { get; set; }
}

public enum UserStatus
{
    Active = 0,
    Disabled = 1,
    Locked = 2,
    Suspended = 3
}
