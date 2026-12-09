using Forum.BuildingBlocks.Application;
using Forum.Discussions.Api.Infrastructure.Persistence;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;
using Microsoft.EntityFrameworkCore;

namespace Forum.Discussions.Api.Features.ListPosts;

// The read side: plain SQL straight to the DTO, no aggregates. Keyset paging on the post ID, which is a
// Guid v7 and so grows with creation time (PostgreSQL compares uuids byte by byte, i.e. by time first).
// It stays stable while new posts arrive, unlike OFFSET. One extra row tells whether a next page exists.
public sealed class ListPostsHandler(DiscussionsDbContext db) : IQueryHandler<ListPostsQuery, PostsPage>
{
    public async Task<Result<PostsPage>> HandleAsync(ListPostsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Limit is < 1 or > ListPostsQuery.MaxLimit)
        {
            return new ValidationError($"Limit must be 1-{ListPostsQuery.MaxLimit}.");
        }

        // EF wraps the SQL as a subquery, so the cursor filter, order and limit compose in LINQ.
        var posts = db.Database.SqlQuery<PostSummary>(
            $"""
            SELECT id AS "Id", author_id AS "AuthorId", author_name AS "AuthorName",
                   content AS "Content", created_at AS "CreatedAt"
            FROM posts
            """
        );
        if (query.Before is { } before)
        {
            posts = posts.Where(p => p.Id < before);
        }

        var rows = await posts.OrderByDescending(p => p.Id).Take(query.Limit + 1).ToListAsync(cancellationToken);

        var items = rows.Take(query.Limit).ToList();
        Guid? nextCursor = rows.Count > query.Limit ? items[^1].Id : null;
        return new PostsPage(items, nextCursor);
    }
}
