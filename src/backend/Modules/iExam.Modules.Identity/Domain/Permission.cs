namespace iExam.Modules.Identity.Domain;

/// <summary>A permission in the catalogue. Seeded from <see cref="Authorization.Permissions.All"/>.</summary>
public sealed class Permission
{
    public required string Code { get; set; }
    public required string Module { get; set; }
    public string? Description { get; set; }
}
