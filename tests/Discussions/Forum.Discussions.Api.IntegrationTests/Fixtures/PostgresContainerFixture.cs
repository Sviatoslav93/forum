using Testcontainers.PostgreSql;

namespace Forum.Discussions.Api.IntegrationTests.Fixtures;

// One PostgreSQL container for the whole test run; each factory uses its own database in it.
public sealed class PostgresContainerFixture : IAsyncLifetime
{
    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => Container.StartAsync();

    public Task DisposeAsync() => Container.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresContainerFixture>
{
    public const string Name = "PostgreSQL";
}
