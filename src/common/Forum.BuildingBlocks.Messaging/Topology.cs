using RabbitMQ.Client;

namespace Forum.BuildingBlocks.Messaging;

/// <summary>
/// The broker layout every service agrees on. All integration events go to one topic exchange, with the
/// contract's type name as the routing key. Each service has one durable queue, named after the service and
/// bound to the events it consumes, and a dead-letter queue for the messages it could not handle.
/// </summary>
public static class Topology
{
    public const string Exchange = "forum.events";

    public const string DeadLetterExchange = "forum.events.dlx";

    public static string QueueFor(string service) => service;

    public static string DeadLetterQueueFor(string service) => $"{service}.dlq";

    public static string RoutingKeyFor(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);
        return eventType.Name;
    }

    /// <summary>Declares both exchanges. Declaring is idempotent, so every publisher and consumer does it.</summary>
    public static async Task DeclareExchangesAsync(IChannel channel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(channel);
        await channel.ExchangeDeclareAsync(
            Exchange,
            ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken
        );
        await channel.ExchangeDeclareAsync(
            DeadLetterExchange,
            ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken
        );
    }

    /// <summary>Declares a service's queue, its bindings, and its dead-letter queue.</summary>
    public static async Task DeclareServiceQueueAsync(
        IChannel channel,
        string service,
        IEnumerable<string> routingKeys,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(routingKeys);
        await DeclareExchangesAsync(channel, cancellationToken);

        var deadLetterQueue = DeadLetterQueueFor(service);
        await channel.QueueDeclareAsync(
            deadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken
        );
        await channel.QueueBindAsync(
            deadLetterQueue,
            DeadLetterExchange,
            service,
            cancellationToken: cancellationToken
        );

        var queue = QueueFor(service);
        await channel.QueueDeclareAsync(
            queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = DeadLetterExchange,
                ["x-dead-letter-routing-key"] = service,
            },
            cancellationToken: cancellationToken
        );
        foreach (var routingKey in routingKeys)
        {
            await channel.QueueBindAsync(queue, Exchange, routingKey, cancellationToken: cancellationToken);
        }
    }
}
