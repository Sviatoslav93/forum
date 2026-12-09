using Forum.Discussions.Api.Infrastructure.Persistence;

namespace Forum.Discussions.Api.IntegrationTests.Fixtures;

// The real service against a fresh database. Tokens come from TestTokens instead of the identity server.
public sealed class DiscussionsWebApplicationFactory(string containerConnectionString)
    : ForumApiFactory<Program, DiscussionsDbContext>(
        containerConnectionString,
        DbSetup.ConnectionStringName,
        "discussions_test"
    );
