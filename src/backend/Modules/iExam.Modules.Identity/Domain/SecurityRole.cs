using iExam.SharedKernel.Domain;

namespace iExam.Modules.Identity.Domain;

/// <summary>A named, configurable set of permissions. System roles are seeded and cannot be deleted.</summary>
public sealed class SecurityRole : Entity
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public RoleLevel Level { get; set; }
    public bool IsSystem { get; set; }

    public ICollection<RolePermission> Permissions { get; set; } = [];
}

public enum RoleLevel
{
    Board = 0,
    Institution = 1
}

/// <summary>Join row granting a permission to a role.</summary>
public sealed class RolePermission
{
    public long RoleId { get; set; }
    public required string PermissionCode { get; set; }
}

/// <summary>
/// Binds a role to a user within a <see cref="Authorization.ScopeType"/> + scope id, for a validity window.
/// The effective authority of a user is the union of their active assignments.
/// </summary>
public sealed class UserRoleAssignment : Entity, IAuditable
{
    public long UserId { get; set; }
    public long RoleId { get; set; }
    public Authorization.ScopeType ScopeType { get; set; }

    /// <summary>The scope's target id (e.g. institution id). Null for Board scope.</summary>
    public long? ScopeId { get; set; }

    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset? ValidTo { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}
