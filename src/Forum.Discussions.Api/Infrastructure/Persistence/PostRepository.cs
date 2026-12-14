using Forum.BuildingBlocks.Domain;
using Forum.Discussions.Api.Domain.Posts;

namespace Forum.Discussions.Api.Infrastructure.Persistence;

// Saving runs the OutboxInterceptor, which writes the post's events to the outbox in the same transaction as the
// post.
internal sealed class PostRepository(DiscussionsDbContext db) : IPostRepository
{
    public IUnitOfWork UnitOfWork => db;

    public Post Add(Post post) => db.Posts.Add(post).Entity;
}
