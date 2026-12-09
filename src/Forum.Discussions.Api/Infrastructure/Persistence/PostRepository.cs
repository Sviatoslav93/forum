using Forum.Discussions.Api.Domain.Posts;

namespace Forum.Discussions.Api.Infrastructure.Persistence;

// SaveChanges runs the OutboxInterceptor, which writes the post's events to the outbox in the same
// transaction as the post.
internal sealed class PostRepository(DiscussionsDbContext db) : IPostRepository
{
    public async Task AddAsync(Post post, CancellationToken cancellationToken)
    {
        db.Posts.Add(post);
        await db.SaveChangesAsync(cancellationToken);
    }
}
