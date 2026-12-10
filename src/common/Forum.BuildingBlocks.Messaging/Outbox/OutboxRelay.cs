using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Forum.BuildingBlocks.Messaging.Outbox;

/// <summary>
/// Publishes the outbox to the broker. Every second it locks a batch of unpublished messages, publishes each
/// with publisher confirms, and marks the confirmed ones processed. Delivery is at least once: a crash between
/// the confirm and the commit publishes a message again, which the consumers' inbox absorbs.
/// </summary>
/// <remarks>
/// <para>
/// Messages are published as mandatory. One that no queue is bound for comes back from the broker and stays
/// in the outbox, to be tried again. So an event is not lost when its consumer has not declared its queue yet,
/// for example on the first start, or before the consuming service exists.
/// </para>
/// <para>
/// A poll that finds nothing leaves no trace. A batch is traced as one <see cref="MessagingTelemetry.OutboxPublish"/>
/// span, the root of a trace that the broker carries on to the consumers.
/// </para>
/// </remarks>
public sealed partial class OutboxRelay<TDbContext>(
    IServiceProvider services,
    TimeProvider clock,
    ILogger<OutboxRelay<TDbContext>> logger
) : BackgroundService
    where TDbContext : DbContext
{
    private const int BatchSize = 50;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // The relay must outlive a broker or database outage: log, reconnect, retry.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                LogRelayFailed(exception);
                await DropChannelAsync();
            }

            try
            {
                await Task.Delay(PollInterval, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Publishes one batch and returns how many messages the broker confirmed.</summary>
    public async Task<int> PublishPendingAsync(CancellationToken cancellationToken)
    {
        var channel = await GetChannelAsync(cancellationToken);

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();

        return await db
            .Database.CreateExecutionStrategy()
            .ExecuteAsync(
                async ct =>
                {
                    db.ChangeTracker.Clear();

                    // Most polls find nothing. Their SQL stays out of the traces; a batch gets a span of its own.
                    using var untraced = MessagingTelemetry.SuppressSqlTracing();
                    await using var transaction = await db.Database.BeginTransactionAsync(ct);

                    // SKIP LOCKED: several instances of a service can relay side by side without
                    // publishing the same message twice.
                    var batch = await db.Set<OutboxMessage>()
                        .FromSql(
                            $"""
                            SELECT * FROM outbox_messages
                            WHERE processed_at IS NULL
                            ORDER BY occurred_at
                            LIMIT {BatchSize}
                            FOR UPDATE SKIP LOCKED
                            """
                        )
                        .ToListAsync(ct);

                    if (batch.Count == 0)
                    {
                        return 0;
                    }

                    untraced.Dispose();
                    using var activity = MessagingTelemetry.Source.StartActivity(MessagingTelemetry.OutboxPublish);
                    activity?.SetTag("messaging.system", "rabbitmq");
                    activity?.SetTag("messaging.batch.message_count", batch.Count);

                    try
                    {
                        var published = 0;
                        foreach (var message in batch)
                        {
                            if (await TryPublishAsync(channel, message, ct))
                            {
                                message.ProcessedAt = clock.GetUtcNow();
                                published++;
                            }
                        }

                        await db.SaveChangesAsync(ct);
                        await transaction.CommitAsync(ct);
                        activity?.SetTag("forum.outbox.published_count", published);
                        return published;
                    }
                    catch (Exception exception)
                    {
                        activity?.AddException(exception).SetStatus(ActivityStatusCode.Error);
                        throw;
                    }
                },
                cancellationToken
            );
    }

    private async Task<bool> TryPublishAsync(IChannel channel, OutboxMessage message, CancellationToken ct)
    {
        var properties = new BasicProperties
        {
            MessageId = message.Id.ToString(),
            Type = message.Type,
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            Timestamp = new AmqpTimestamp(message.OccurredAt.ToUnixTimeSeconds()),
        };

        try
        {
            // With confirmation tracking on, this completes only when the broker has confirmed the message.
            await channel.BasicPublishAsync(
                Topology.Exchange,
                message.Type,
                mandatory: true,
                properties,
                Encoding.UTF8.GetBytes(message.Payload),
                ct
            );
            return true;
        }
        catch (PublishException exception) when (exception.IsReturn)
        {
            LogUnroutable(message.Type, message.Id.ToString("D", CultureInfo.InvariantCulture));
            return false;
        }
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        await DropChannelAsync();
        var connection = services.GetRequiredService<IConnection>();
        var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken
        );
        await Topology.DeclareExchangesAsync(channel, cancellationToken);
        _channel = channel;
        return channel;
    }

    private async Task DropChannelAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await DropChannelAsync();
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Publishing the outbox failed; retrying")]
    private partial void LogRelayFailed(Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "No queue is bound for {Type} (message {MessageId}); it stays in the outbox"
    )]
    private partial void LogUnroutable(string type, string messageId);
}
