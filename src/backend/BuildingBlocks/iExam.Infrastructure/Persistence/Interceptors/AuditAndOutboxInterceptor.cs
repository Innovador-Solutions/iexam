using System.Text.Json;
using iExam.Infrastructure.Execution;
using iExam.Infrastructure.Outbox;
using iExam.SharedKernel.Domain;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace iExam.Infrastructure.Persistence.Interceptors;

/// <summary>
/// On every save: stamps <see cref="IAuditable"/> provenance, maps soft deletes, and writes each aggregate's
/// domain events into the outbox in the same transaction. This guarantees no state change is committed
/// without its events captured.
/// </summary>
public sealed class AuditAndOutboxInterceptor(IExecutionContext execution, IClock clock) : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            Apply(eventData.Context);
        }

        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            Apply(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext context)
    {
        var now = clock.UtcNow;
        var actor = execution.ActorId;

        foreach (var entry in context.ChangeTracker.Entries<IAuditable>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAtUtc = now;
                    entry.Entity.CreatedBy = actor;
                    break;
                case EntityState.Modified:
                    entry.Entity.ModifiedAtUtc = now;
                    entry.Entity.ModifiedBy = actor;
                    break;
            }
        }

        foreach (var entry in context.ChangeTracker.Entries<ISoftDeletable>())
        {
            if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Entity.IsDeleted = true;
                entry.Entity.DeletedAtUtc = now;
            }
        }

        // Transactional outbox: collect domain events raised by aggregates in this unit of work.
        var roots = context.ChangeTracker.Entries<AggregateRoot>()
            .Where(e => e.Entity.DomainEvents.Count > 0)
            .Select(e => e.Entity)
            .ToList();

        foreach (var root in roots)
        {
            foreach (var domainEvent in root.DomainEvents)
            {
                context.Set<OutboxMessage>().Add(new OutboxMessage
                {
                    MessageId = domainEvent.EventId,
                    Type = domainEvent.EventType,
                    Payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType(), JsonOptions),
                    OccurredAtUtc = now,
                    CorrelationId = execution.CorrelationId
                });
            }

            root.ClearDomainEvents();
        }
    }
}
