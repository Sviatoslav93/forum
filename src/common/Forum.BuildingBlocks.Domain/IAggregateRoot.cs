namespace Forum.BuildingBlocks.Domain;

/// <summary>
/// The entry point of an aggregate. Infrastructure uses it to collect and dispatch domain events.
/// </summary>
public interface IAggregateRoot
{
    IReadOnlyList<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
