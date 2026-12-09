using Forum.BuildingBlocks.Application;
using Forum.Discussions.Api.Infrastructure.Http;

namespace Forum.Discussions.Api.Features.ListPosts;

// GET /api/posts?limit=20&before=<nextCursor> → 200 { "items": [...], "nextCursor": "..." | null }
public static class ListPostsEndpoint
{
    public static RouteGroupBuilder MapListPosts(this RouteGroupBuilder posts)
    {
        ArgumentNullException.ThrowIfNull(posts);
        posts.MapGet("", HandleAsync);
        return posts;
    }

    private static async Task<IResult> HandleAsync(
        IQueryHandler<ListPostsQuery, PostsPage> handler,
        CancellationToken cancellationToken,
        int limit = ListPostsQuery.DefaultLimit,
        Guid? before = null
    )
    {
        var result = await handler.HandleAsync(new ListPostsQuery(limit, before), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }
}
