using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Domain.Posts;

namespace Forum.Discussions.Api.Tests.Features;

internal sealed class FakePostRepository : IPostRepository
{
    public List<Post> Added { get; } = [];

    public Task AddAsync(Post post, CancellationToken cancellationToken)
    {
        Added.Add(post);
        return Task.CompletedTask;
    }
}

internal sealed class FakeBlockedAuthors : IBlockedAuthors
{
    public HashSet<UserId> Blocked { get; } = [];

    public Task<bool> IsBlockedAsync(UserId userId, CancellationToken cancellationToken) =>
        Task.FromResult(Blocked.Contains(userId));

    public Task BlockAsync(UserId userId, DateTimeOffset blockedAt, CancellationToken cancellationToken)
    {
        Blocked.Add(userId);
        return Task.CompletedTask;
    }
}

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
