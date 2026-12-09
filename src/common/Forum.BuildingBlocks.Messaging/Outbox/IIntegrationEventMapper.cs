using Forum.BuildingBlocks.Domain;
using Forum.Contracts;

namespace Forum.BuildingBlocks.Messaging.Outbox;

/// <summary>
/// Which domain events leave a service, and in what shape. Each service that publishes from its aggregates
/// registers one. Domain events it maps to <see langword="null"/> stay inside the service.
/// </summary>
public interface IIntegrationEventMapper
{
    IIntegrationEvent? From(IDomainEvent domainEvent);
}
