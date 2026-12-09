using Forum.BuildingBlocks.Application;
using Forum.Contracts;
using FunctionalPrimitives;
using FunctionalPrimitives.Monads.Results;
using Microsoft.Extensions.DependencyInjection;

namespace Forum.BuildingBlocks.Messaging.Consumers;

/// <summary>One consumed event: its contract type, the consumer's name (for the inbox), and how to call it.</summary>
public sealed record ConsumerRegistration(
    Type EventType,
    string ConsumerName,
    Func<IServiceProvider, IIntegrationEvent, CancellationToken, Task<Result<Unit>>> HandleAsync
);

/// <summary>The events one service consumes, keyed by routing key (the contract's type name).</summary>
public sealed class ConsumerRegistry(string service)
{
    private readonly Dictionary<string, ConsumerRegistration> _byRoutingKey = new(StringComparer.Ordinal);

    public string Service { get; } = service;

    public IReadOnlyCollection<string> RoutingKeys => _byRoutingKey.Keys;

    public bool TryGet(string routingKey, out ConsumerRegistration registration) =>
        _byRoutingKey.TryGetValue(routingKey, out registration!);

    internal void Add<TEvent, TConsumer>()
        where TEvent : IIntegrationEvent
        where TConsumer : IIntegrationEventConsumer<TEvent>
    {
        var routingKey = Topology.RoutingKeyFor(typeof(TEvent));
        if (_byRoutingKey.ContainsKey(routingKey))
        {
            throw new InvalidOperationException($"'{Service}' already has a consumer for {routingKey}.");
        }

        _byRoutingKey[routingKey] = new ConsumerRegistration(
            typeof(TEvent),
            typeof(TConsumer).Name,
            (services, integrationEvent, cancellationToken) =>
                services
                    .GetRequiredService<IIntegrationEventConsumer<TEvent>>()
                    .HandleAsync((TEvent)integrationEvent, cancellationToken)
        );
    }
}
