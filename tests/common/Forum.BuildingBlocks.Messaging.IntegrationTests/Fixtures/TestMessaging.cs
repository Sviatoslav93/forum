using System.Collections.Concurrent;
using Forum.BuildingBlocks.Application;
using Forum.BuildingBlocks.Messaging.Consumers;
using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Contracts;
using FunctionalPrimitives;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using RabbitMQ.Client;

namespace Forum.BuildingBlocks.Messaging.IntegrationTests.Fixtures;

public sealed record TestEvent(Guid EventId, DateTimeOffset OccurredAt, string Text) : IIntegrationEvent;

public sealed record FailingEvent(Guid EventId, DateTimeOffset OccurredAt) : IIntegrationEvent;

/// <summary>Its consumer throws on the first <see cref="FlakyEventConsumer.FailuresBeforeSuccess"/> attempts.</summary>
public sealed record FlakyEvent(Guid EventId, DateTimeOffset OccurredAt) : IIntegrationEvent;

/// <summary>Its consumer always throws.</summary>
public sealed record ThrowingEvent(Guid EventId, DateTimeOffset OccurredAt) : IIntegrationEvent;

/// <summary>
/// Its consumer returns a conflict on the first <see cref="ConflictingEventConsumer.ConflictsBeforeSuccess"/> attempts.
/// </summary>
public sealed record ConflictingEvent(Guid EventId, DateTimeOffset OccurredAt) : IIntegrationEvent;

/// <summary>Its consumer always returns a conflict.</summary>
public sealed record AlwaysConflictingEvent(Guid EventId, DateTimeOffset OccurredAt) : IIntegrationEvent;

/// <summary>Its consumer always returns a <see cref="TransientError"/>.</summary>
public sealed record TransientlyFailingEvent(Guid EventId, DateTimeOffset OccurredAt) : IIntegrationEvent;

/// <summary>Published, but no queue is ever bound for it.</summary>
public sealed record UnroutedEvent(Guid EventId, DateTimeOffset OccurredAt) : IIntegrationEvent;

public sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyMessaging();
}

/// <summary>What the test consumers saw, in order.</summary>
public sealed class ReceivedEvents
{
    public ConcurrentQueue<TestEvent> Items { get; } = new();

    /// <summary>How many times each event reached a consumer, whatever the outcome.</summary>
    public ConcurrentDictionary<Guid, int> Attempts { get; } = new();

    public ConcurrentQueue<Guid> Handled { get; } = new();
}

public sealed class TestEventConsumer(ReceivedEvents received) : IIntegrationEventConsumer<TestEvent>
{
    public Task<Result<Unit>> HandleAsync(TestEvent integrationEvent, CancellationToken cancellationToken)
    {
        received.Items.Enqueue(integrationEvent);
        return Task.FromResult<Result<Unit>>(Unit.Value);
    }
}

public sealed class FailingEventConsumer : IIntegrationEventConsumer<FailingEvent>
{
    public Task<Result<Unit>> HandleAsync(FailingEvent integrationEvent, CancellationToken cancellationToken) =>
        Task.FromResult<Result<Unit>>(new ValidationError("This event can never be handled."));
}

public sealed class FlakyEventConsumer(ReceivedEvents received) : IIntegrationEventConsumer<FlakyEvent>
{
    public const int FailuresBeforeSuccess = 2;

    public Task<Result<Unit>> HandleAsync(FlakyEvent integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var attempt = received.Attempts.AddOrUpdate(integrationEvent.EventId, 1, (_, count) => count + 1);
        if (attempt <= FailuresBeforeSuccess)
        {
            throw new InvalidOperationException($"Transient failure, attempt {attempt}.");
        }

        received.Handled.Enqueue(integrationEvent.EventId);
        return Task.FromResult<Result<Unit>>(Unit.Value);
    }
}

public sealed class ThrowingEventConsumer(ReceivedEvents received) : IIntegrationEventConsumer<ThrowingEvent>
{
    public Task<Result<Unit>> HandleAsync(ThrowingEvent integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        received.Attempts.AddOrUpdate(integrationEvent.EventId, 1, (_, count) => count + 1);
        throw new InvalidOperationException("This consumer always throws.");
    }
}

public sealed class ConflictingEventConsumer(ReceivedEvents received) : IIntegrationEventConsumer<ConflictingEvent>
{
    public const int ConflictsBeforeSuccess = 2;

    public Task<Result<Unit>> HandleAsync(ConflictingEvent integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var attempt = received.Attempts.AddOrUpdate(integrationEvent.EventId, 1, (_, count) => count + 1);
        if (attempt <= ConflictsBeforeSuccess)
        {
            return Task.FromResult<Result<Unit>>(new ConflictError($"Lost a concurrent save, attempt {attempt}."));
        }

        received.Handled.Enqueue(integrationEvent.EventId);
        return Task.FromResult<Result<Unit>>(Unit.Value);
    }
}

public sealed class AlwaysConflictingEventConsumer(ReceivedEvents received)
    : IIntegrationEventConsumer<AlwaysConflictingEvent>
{
    public Task<Result<Unit>> HandleAsync(AlwaysConflictingEvent integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        received.Attempts.AddOrUpdate(integrationEvent.EventId, 1, (_, count) => count + 1);
        return Task.FromResult<Result<Unit>>(new ConflictError("Always loses a concurrent save."));
    }
}

public sealed class TransientlyFailingEventConsumer(ReceivedEvents received)
    : IIntegrationEventConsumer<TransientlyFailingEvent>
{
    public Task<Result<Unit>> HandleAsync(TransientlyFailingEvent integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        received.Attempts.AddOrUpdate(integrationEvent.EventId, 1, (_, count) => count + 1);
        return Task.FromResult<Result<Unit>>(new TransientError("An unusable answer, every time."));
    }
}

/// <summary>A host with the messaging building block, a fresh database, and a service name of its own.</summary>
public sealed class TestMessaging : IAsyncDisposable
{
    private TestMessaging(IHost host, string service, string database)
    {
        Host = host;
        Service = service;
        Database = database;
    }

    public IHost Host { get; }

    public string Service { get; }

    public string Database { get; }

    public IServiceProvider Services => Host.Services;

    public static async Task<TestMessaging> CreateAsync(BrokerFixture broker)
    {
        ArgumentNullException.ThrowIfNull(broker);
        var service = $"test-{Guid.NewGuid():N}";
        var database = service.Replace('-', '_');
        var connectionString = new NpgsqlConnectionStringBuilder(broker.Postgres.GetConnectionString())
        {
            Database = database,
        }.ConnectionString;

        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Configuration[$"ConnectionStrings:{MessagingSetup.ConnectionStringName}"] =
            broker.RabbitMq.GetConnectionString();
        builder.Services.AddDbContext<TestDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure().ExcludeRelayPollsFromTraces())
        );
        builder.Services.AddSingleton<ReceivedEvents>();
        builder
            .AddMessaging<TestDbContext>(service)
            .Consume<TestEvent, TestEventConsumer>()
            .Consume<FailingEvent, FailingEventConsumer>()
            .Consume<FlakyEvent, FlakyEventConsumer>()
            .Consume<ThrowingEvent, ThrowingEventConsumer>()
            .Consume<ConflictingEvent, ConflictingEventConsumer>()
            .Consume<AlwaysConflictingEvent, AlwaysConflictingEventConsumer>()
            .Consume<TransientlyFailingEvent, TransientlyFailingEventConsumer>();

        var host = builder.Build();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<TestDbContext>().Database.EnsureCreatedAsync();
        }

        return new TestMessaging(host, service, database);
    }

    public ReceivedEvents Received => Services.GetRequiredService<ReceivedEvents>();

    public OutboxRelay<TestDbContext> Relay =>
        Services.GetServices<IHostedService>().OfType<OutboxRelay<TestDbContext>>().Single();

    public async Task AddToOutboxAsync(params IIntegrationEvent[] events)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        foreach (var integrationEvent in events)
        {
            db.Add(OutboxMessage.From(integrationEvent));
        }

        await db.SaveChangesAsync();
    }

    public async Task<List<OutboxMessage>> OutboxAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<TestDbContext>()
            .Set<OutboxMessage>()
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<Result<Unit>> DispatchAsync<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<IntegrationEventDispatcher<TestDbContext>>()
            .DispatchAsync(integrationEvent, CancellationToken.None);
    }

    public async Task<int> InboxCountAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TestDbContext>().Set<Inbox.InboxMessage>().CountAsync();
    }

    /// <summary>Takes one message off a queue, or returns null if it stays empty until the timeout.</summary>
    public async Task<BasicGetResult?> GetAsync(string queue, TimeSpan timeout)
    {
        await using var channel = await Services.GetRequiredService<IConnection>().CreateChannelAsync();
        var deadline = DateTimeOffset.UtcNow + timeout;
        do
        {
            if (await channel.BasicGetAsync(queue, autoAck: true) is { } message)
            {
                return message;
            }

            await Task.Delay(100);
        } while (DateTimeOffset.UtcNow < deadline);

        return null;
    }

    /// <summary>Waits until the consumer host has declared this service's queues.</summary>
    public async Task WaitForQueueAsync(TimeSpan timeout)
    {
        var connection = Services.GetRequiredService<IConnection>();
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (true)
        {
            // A failed passive declare closes the channel, so each attempt gets a new one.
            await using var channel = await connection.CreateChannelAsync();
            try
            {
                await channel.QueueDeclarePassiveAsync(Topology.DeadLetterQueueFor(Service));
                await channel.QueueDeclarePassiveAsync(Topology.QueueFor(Service));
                return;
            }
            catch (RabbitMQ.Client.Exceptions.OperationInterruptedException) when (DateTimeOffset.UtcNow < deadline)
            {
                await Task.Delay(100);
            }
        }
    }

    /// <summary>Declares this service's queue now, as the consumer host would on start.</summary>
    public async Task DeclareQueueAsync(params string[] routingKeys)
    {
        await using var channel = await Services.GetRequiredService<IConnection>().CreateChannelAsync();
        await Topology.DeclareServiceQueueAsync(channel, Service, routingKeys, CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<TestDbContext>().Database.EnsureDeletedAsync();
        }

        Host.Dispose();
    }
}
