using iExam.SharedKernel.Domain;

namespace iExam.Modules.Organization.Domain;

/// <summary>
/// A registered institution — the tenant boundary. Implements <see cref="ITenantOwned"/> against its own id
/// so the shared query filter shows an institution user only their own institution while the Board sees all.
/// </summary>
public sealed class Institution : AggregateRoot, IAuditable, ITenantRoot, ISoftDeletable
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Address { get; set; }
    public InstitutionStatus Status { get; set; } = InstitutionStatus.Active;

    public ICollection<Campus> Campuses { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}

public enum InstitutionStatus
{
    Active = 0,
    Suspended = 1,
    Closed = 2
}

/// <summary>A branch/campus of an institution.</summary>
public sealed class Campus : AggregateRoot, IAuditable, ICampusOwned, ISoftDeletable
{
    public long InstitutionId { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Address { get; set; }
    public CampusStatus Status { get; set; } = CampusStatus.Active;

    long ICampusOwned.CampusId => Id;

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}

public enum CampusStatus
{
    Active = 0,
    Inactive = 1
}

/// <summary>
/// An examination venue. Board/Registrar-managed master data, reusable across examinations. May be a campus
/// (<see cref="CampusId"/> set) or a separately hired hall (null). Not tenant-owned.
/// </summary>
public sealed class ExamVenue : AggregateRoot, IAuditable, ISoftDeletable
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public long? CampusId { get; set; }
    public long? InstitutionId { get; set; }
    public string? Address { get; set; }
    public int? Capacity { get; set; }
    public VenueStatus Status { get; set; } = VenueStatus.Active;

    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
}

public enum VenueStatus
{
    Active = 0,
    Inactive = 1
}
