using FunctionalPrimitives;
using FunctionalPrimitives.Monads.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Forum.BuildingBlocks.Messaging.Consumers;

/// <summary>
/// Consumes the service's queue and hands each message to <see cref="IntegrationEventDispatcher{TDbContext}"/>
/// in a fresh scope. A message is acked once handled (or recognised as a duplicate). A failed result is a
/// message that will never succeed, so it goes straight to the dead-letter queue. An exception may be
/// transient: the message is handled again, after a growing delay, up to <see cref="MaxAttempts"/> times in
/// all, then dead-lettered. The retries happen here, not by requeueing, because the broker's redelivered flag
/// is also set after a restart and so can't count attempts.
/// </summary>
public sealed partial class RabbitMqConsumerHost<TDbContext>(
    IServiceProvider services,
    ConsumerRegistry registry,
    ILogger<RabbitMqConsumerHost<TDbContext>> logger
) : BackgroundService
    where TDbContext : DbContext
{
    /// <summary>How many times a message whose handling throws is tried before it is dead-lettered.</summary>
    public const int MaxAttempts = 3;

    private const ushort PrefetchCount = 10;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (registry.RoutingKeys.Count == 0)
        {
            return;
        }

        // Retry until the queue is set up. After that the client's automatic recovery restores the
        // connection, the channel and this consumer by itself.
        while (_channel is null)
        {
            try
            {
                _channel = await StartConsumingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // The broker may not be up yet: log and try again.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                LogStartFailed(exception, registry.Service);
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }
    }

    private async Task<IChannel> StartConsumingAsync(CancellationToken stoppingToken)
    {
        var connection = services.GetRequiredService<IConnection>();
        var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await Topology.DeclareServiceQueueAsync(channel, registry.Service, registry.RoutingKeys, stoppingToken);
        await channel.BasicQosAsync(0, PrefetchCount, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => HandleAsync(channel, delivery, stoppingToken);
        await channel.BasicConsumeAsync(Topology.QueueFor(registry.Service), autoAck: false, consumer, stoppingToken);
        return channel;
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            Result<Unit> result;
            try
            {
                result = await DispatchAsync(delivery, stoppingToken);
            }
#pragma warning disable CA1031 // Any exception: retry, then dead-letter. Never crash the consumer.
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
#pragma warning restore CA1031
            {
                LogFailed(exception, delivery.RoutingKey, delivery.BasicProperties.MessageId, attempt, MaxAttempts);
                if (attempt < MaxAttempts && await TryDelayAsync(attempt, stoppingToken))
                {
                    continue;
                }

                // Out of attempts: dead-letter. Shutting down: leave it unacked, so the broker delivers it again.
                if (!stoppingToken.IsCancellationRequested)
                {
                    await channel.BasicNackAsync(
                        delivery.DeliveryTag,
                        multiple: false,
                        requeue: false,
                        CancellationToken.None
                    );
                }

                return;
            }

            if (result.IsSuccess)
            {
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
                return;
            }

            LogRejected(
                delivery.RoutingKey,
                delivery.BasicProperties.MessageId,
                string.Join("; ", result.Errors.Select(e => e.Message))
            );
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, stoppingToken);
            return;
        }
    }

    private async Task<Result<Unit>> DispatchAsync(BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        await using var scope = services.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IntegrationEventDispatcher<TDbContext>>();
        return await dispatcher.DispatchAsync(delivery.RoutingKey, delivery.Body, stoppingToken);
    }

    /// <summary>Waits 1 s after the first attempt, 2 s after the second, ...; false if the host is stopping.</summary>
    private static async Task<bool> TryDelayAsync(int attempt, CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(attempt), stoppingToken);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not start consuming queue '{Service}'; retrying")]
    private partial void LogStartFailed(Exception exception, string service);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "{Type} (message {MessageId}) was rejected and dead-lettered: {Errors}"
    )]
    private partial void LogRejected(string type, string? messageId, string errors);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Handling {Type} (message {MessageId}) threw on attempt {Attempt} of {MaxAttempts}"
    )]
    private partial void LogFailed(Exception exception, string type, string? messageId, int attempt, int maxAttempts);
}
