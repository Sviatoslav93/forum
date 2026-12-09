using Forum.Contracts.Discussions;
using Forum.Moderation.Api.Infrastructure.Persistence;

namespace Forum.Moderation.Api.IntegrationTests.Fixtures;

// The real service against a fresh database. Tokens come from TestTokens instead of the identity server.
public sealed class ModerationWebApplicationFactory(string containerConnectionString)
    : ForumApiFactory<Program, ModerationDbContext>(
        containerConnectionString,
        DbSetup.ConnectionStringName,
        "moderation_test"
    )
{
    /// <summary>A post by this author, as Moderation learns about it: through PostCreated.</summary>
    public async Task<Guid> PostByAsync(Guid authorId, string content = "Buy cheap pills")
    {
        var postId = Guid.CreateVersion7();
        var now = DateTimeOffset.UtcNow;
        await DeliverAsync(new PostCreated(Guid.CreateVersion7(), now, postId, authorId, content, now));
        return postId;
    }
}
