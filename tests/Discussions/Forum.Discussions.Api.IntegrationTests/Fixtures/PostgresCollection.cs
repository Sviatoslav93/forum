using Forum.Testing;

namespace Forum.Discussions.Api.IntegrationTests.Fixtures;

// xUnit finds collection definitions only in the test assembly, so each test project declares its own.
[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresContainerFixture>
{
    public const string Name = "PostgreSQL";
}
