using Forum.BuildingBlocks.Domain;
using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Domain.Posts;

namespace Forum.Discussions.Api.Tests.Features;

/// <summary>The posts in memory. It is its own unit of work: saving keeps what was added.</summary>
internal sealed class FakePostRepository : IPostRepository, IUnitOfWork
{
    private readonly List<Post> _staged = [];

    /// <summary>The posts saved.</summary>
    public List<Post> Added { get; } = [];

    public IUnitOfWork UnitOfWork => this;

    public Post Add(Post post)
    {
        _staged.Add(post);
        return post;
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var count = _staged.Count;
        Added.AddRange(_staged);
        _staged.Clear();
        return Task.FromResult(count);
    }

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await SaveChangesAsync(cancellationToken);
        return true;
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
