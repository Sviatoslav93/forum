using Forum.BuildingBlocks.Application;
using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Infrastructure.Persistence;
using FunctionalPrimitives.Monads.Results;
using Microsoft.EntityFrameworkCore;

namespace Forum.Discussions.Api.Features.CountMyPosts;

// The read side: a COUNT over the author_id index.
public sealed class CountMyPostsHandler(DiscussionsDbContext db) : IQueryHandler<CountMyPostsQuery, MyPostCount>
{
    public async Task<Result<MyPostCount>> HandleAsync(CountMyPostsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var authorId = UserId.From(query.AuthorId);
        var count = await db.Posts.CountAsync(p => p.AuthorId == authorId, cancellationToken);
        return new MyPostCount(count);
    }
}
