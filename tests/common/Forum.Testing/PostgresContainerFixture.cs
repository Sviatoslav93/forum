using Testcontainers.PostgreSql;
using Xunit;

namespace Forum.Testing;

/// <summary>
/// One PostgreSQL container for a whole test run; each factory uses its own database in it. xUnit finds
/// collection definitions only in the test assembly, so each test project declares its own collection
/// (<c>[CollectionDefinition] ... : ICollectionFixture&lt;PostgresContainerFixture&gt;</c>).
/// </summary>
public sealed class PostgresContainerFixture : IAsyncLifetime
{
    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => Container.StartAsync();

    public Task DisposeAsync() => Container.DisposeAsync().AsTask();
}
