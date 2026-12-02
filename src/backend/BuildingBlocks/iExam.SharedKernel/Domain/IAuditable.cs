namespace iExam.SharedKernel.Domain;

/// <summary>Standard provenance columns stamped automatically by the persistence interceptor.</summary>
public interface IAuditable
{
    DateTimeOffset CreatedAtUtc { get; set; }
    long? CreatedBy { get; set; }
    DateTimeOffset? ModifiedAtUtc { get; set; }
    long? ModifiedBy { get; set; }
}

/// <summary>Marks tenant-owned rows carrying a denormalized institution id for query filters and RLS.</summary>
public interface ITenantOwned
{
    long InstitutionId { get; }
}

/// <summary>
/// Marks the institution aggregate itself (the tenant boundary). Filtered on its own <c>Id</c> rather than a
/// separate InstitutionId column.
/// </summary>
public interface ITenantRoot
{
}

/// <summary>Marks rows further narrowed to a campus.</summary>
public interface ICampusOwned : ITenantOwned
{
    long CampusId { get; }
}

/// <summary>Soft-delete marker (master data only; transactional/exam/result data is never app-deleted).</summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTimeOffset? DeletedAtUtc { get; set; }
}
