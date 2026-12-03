namespace iExam.Infrastructure.Identity;

/// <summary>
/// A Super Admin. Deliberately stored apart from <see cref="AppUser"/> in its own table with its own auth
/// scheme, so a platform admin is never a row in the tenant-facing user directory and cannot appear in
/// institution reports or role lists. Password is hashed with the ASP.NET Identity password hasher; MFA is
/// mandatory.
/// </summary>
public sealed class PlatformAdmin
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public required string UserName { get; set; }
    public required string Email { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }
    public string? AuthenticatorKey { get; set; }
    public bool MfaEnabled { get; set; }
    public PlatformAdminStatus Status { get; set; } = PlatformAdminStatus.Active;
    public bool IsBreakGlass { get; set; }
    public int AccessFailedCount { get; set; }
    public DateTimeOffset? LockoutEndUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedByAdminId { get; set; }
    public DateTimeOffset? LastLoginAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum PlatformAdminStatus
{
    Active = 0,
    Disabled = 1
}
