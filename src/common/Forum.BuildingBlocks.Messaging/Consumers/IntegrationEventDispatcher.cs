using System.Text.Json;
using Forum.Contracts;
using FunctionalPrimitives;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;
using Microsoft.EntityFrameworkCore;

namespace Forum.BuildingBlocks.Messaging.Consumers;

/// <summary>
/// Hands one integration event to its consumer, exactly once per consumer. The inbox row and the consumer's
/// own changes commit in one transaction on the service's DbContext; a redelivered event finds its inbox row
/// and is skipped. A failed result rolls everything back. Scoped: the consumer shares this scope's DbContext.
/// </summary>
public sealed class IntegrationEventDispatcher<TDbContext>(
    TDbContext db,
    IServiceProvider services,
    ConsumerRegistry registry,
    TimeProvider clock
)
    where TDbContext : DbContext
{
    /// <summary>Dispatches a message as it comes off the broker: its routing key and JSON body.</summary>
    public async Task<Result<Unit>> DispatchAsync(
        string routingKey,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken
    )
    {
        if (!registry.TryGet(routingKey, out var registration))
        {
            return new ValidationError($"'{registry.Service}' has no consumer for '{routingKey}'.");
        }

        IIntegrationEvent? integrationEvent;
        try
        {
            integrationEvent =
                JsonSerializer.Deserialize(body.Span, registration.EventType, JsonSerializerOptions.Web)
                as IIntegrationEvent;
        }
        catch (JsonException exception)
        {
            return new ValidationError($"'{routingKey}' is not valid JSON: {exception.Message}");
        }

        return integrationEvent is null
            ? new ValidationError($"'{routingKey}' has an empty body.")
            : await DispatchAsync(integrationEvent, registration, cancellationToken);
    }

    /// <summary>Dispatches an event object directly: what tests use in place of the broker.</summary>
    public Task<Result<Unit>> DispatchAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var routingKey = Topology.RoutingKeyFor(typeof(TEvent));
        return registry.TryGet(routingKey, out var registration)
            ? DispatchAsync(integrationEvent, registration, cancellationToken)
            : Task.FromResult<Result<Unit>>(
                new ValidationError($"'{registry.Service}' has no consumer for '{routingKey}'.")
            );
    }

    private Task<Result<Unit>> DispatchAsync(
        IIntegrationEvent integrationEvent,
        ConsumerRegistration registration,
        CancellationToken cancellationToken
    ) =>
        // The retrying execution strategy needs an explicit transaction to run inside it, as a whole.
        db
            .Database.CreateExecutionStrategy()
            .ExecuteAsync(
                async ct =>
                {
                    db.ChangeTracker.Clear();
                    await using var transaction = await db.Database.BeginTransactionAsync(ct);

                    var firstDelivery = await db.Database.ExecuteSqlAsync(
                        $"""
                        INSERT INTO inbox_messages (message_id, consumer, processed_at)
                        VALUES ({integrationEvent.EventId}, {registration.ConsumerName}, {clock.GetUtcNow()})
                        ON CONFLICT DO NOTHING
                        """,
                        ct
                    );
                    if (firstDelivery == 0)
                    {
                        return Unit.Value;
                    }

                    var result = await registration.HandleAsync(services, integrationEvent, ct);
                    if (result.IsFailure)
                    {
                        await transaction.RollbackAsync(ct);
                        return result;
                    }

                    await transaction.CommitAsync(ct);
                    return result;
                },
                cancellationToken
            );
}
