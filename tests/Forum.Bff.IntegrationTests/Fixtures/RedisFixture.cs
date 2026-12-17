using StackExchange.Redis;
using Testcontainers.Redis;

namespace Forum.Bff.IntegrationTests.Fixtures;

// One Redis container for the whole test run: the BFF keeps its session tickets and Data Protection
// keys there. Every test signs in its own session, so tests don't see each other's entries.
public sealed class RedisFixture : IAsyncLifetime
{
    private readonly RedisContainer _container = new RedisBuilder("redis:7.4-alpine").Build();

    private ConnectionMultiplexer? _connection;

    public string ConnectionString => _container.GetConnectionString();

    public IDatabase Database => _connection!.GetDatabase();

    public IServer Server => _connection!.GetServers().Single();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        _connection = await ConnectionMultiplexer.ConnectAsync($"{ConnectionString},allowAdmin=true");
    }

    public async Task DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class RedisCollection : ICollectionFixture<RedisFixture>
{
    public const string Name = "Redis";
}
