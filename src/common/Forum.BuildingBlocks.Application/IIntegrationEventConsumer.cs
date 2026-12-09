using Forum.Contracts;
using FunctionalPrimitives;
using FunctionalPrimitives.Monads.Results;

namespace Forum.BuildingBlocks.Application;

/// <summary>
/// Consumes an integration event from another context. Events can arrive more than once, so a consumer
/// must be idempotent: handling the same event twice leaves the same state as handling it once.
/// </summary>
public interface IIntegrationEventConsumer<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task<Result<Unit>> HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}
