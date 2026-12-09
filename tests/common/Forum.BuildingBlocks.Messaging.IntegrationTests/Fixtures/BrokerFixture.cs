using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Forum.BuildingBlocks.Messaging.IntegrationTests.Fixtures;

// One PostgreSQL and one RabbitMQ container for the whole run. Each test uses its own database and its own
// service name (and so its own queues), so tests don't see each other's messages.
public sealed class BrokerFixture : IAsyncLifetime
{
    public PostgreSqlContainer Postgres { get; } = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public RabbitMqContainer RabbitMq { get; } = new RabbitMqBuilder("rabbitmq:4-alpine").Build();

    public Task InitializeAsync() => Task.WhenAll(Postgres.StartAsync(), RabbitMq.StartAsync());

    public async Task DisposeAsync()
    {
        await Postgres.DisposeAsync();
        await RabbitMq.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class BrokerCollection : ICollectionFixture<BrokerFixture>
{
    public const string Name = "Broker";
}
