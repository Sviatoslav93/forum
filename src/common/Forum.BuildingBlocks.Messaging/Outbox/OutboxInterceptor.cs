using Forum.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Forum.BuildingBlocks.Messaging.Outbox;

/// <summary>
/// The transactional outbox: just before SaveChanges, turns the domain events of tracked aggregates into
/// outbox messages, so the state change and the events it raised commit (or fail) together. Nothing is
/// published here; that is the relay's job.
/// </summary>
public sealed class OutboxInterceptor(IEnumerable<IIntegrationEventMapper> mappers) : SaveChangesInterceptor
{
    private readonly IIntegrationEventMapper[] _mappers = [.. mappers];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        AddOutboxMessages(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(eventData);
        AddOutboxMessages(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void AddOutboxMessages(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var aggregates = context
            .ChangeTracker.Entries<IAggregateRoot>()
            .Select(entry => entry.Entity)
            .Where(aggregate => aggregate.DomainEvents.Count > 0)
            .ToList();

        foreach (var aggregate in aggregates)
        {
            foreach (var domainEvent in aggregate.DomainEvents)
            {
                foreach (var mapper in _mappers)
                {
                    if (mapper.From(domainEvent) is { } integrationEvent)
                    {
                        context.Add(OutboxMessage.From(integrationEvent));
                    }
                }
            }

            // Cleared now so a retried SaveChanges doesn't write the same events twice.
            aggregate.ClearDomainEvents();
        }
    }
}
