namespace iExam.SharedKernel.Domain;

/// <summary>
/// Base for persistent entities. <see cref="Id"/> is the internal clustered BIGINT key; <see cref="PublicId"/>
/// is the only identifier exposed by APIs (random, IDOR-resistant).
/// </summary>
public abstract class Entity
{
    public long Id { get; protected set; }
    public Guid PublicId { get; protected set; } = Guid.CreateVersion7();
}

/// <summary>
/// An aggregate root: the consistency boundary. Carries optimistic-concurrency token and collects domain
/// events that are published (via the transactional outbox) after the change commits.
/// </summary>
public abstract class AggregateRoot : Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <summary>SQL Server <c>rowversion</c> for optimistic concurrency.</summary>
    public byte[] RowVersion { get; protected set; } = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}
