using Forum.BuildingBlocks.Application;
using Forum.Discussions.Api.Infrastructure.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Forum.Discussions.Api.Features.ListPosts;

// GET /api/posts?limit=20&before=<nextCursor> → 200 { "items": [...], "nextCursor": "..." | null }
public static class ListPostsEndpoint
{
    public static RouteGroupBuilder MapListPosts(this RouteGroupBuilder posts)
    {
        ArgumentNullException.ThrowIfNull(posts);
        posts
            .MapGet("", HandleAsync)
            .WithName("ListPosts")
            .WithSummary("List posts, newest first")
            .WithDescription(
                $"One page of posts. limit: 1-{ListPostsQuery.MaxLimit}, default {ListPostsQuery.DefaultLimit}. "
                    + "before: the previous page's nextCursor; omit it for the first page. "
                    + "nextCursor is null on the last page."
            )
            .ProducesProblem(StatusCodes.Status400BadRequest);
        return posts;
    }

    private static async Task<Results<Ok<PostsPage>, ProblemHttpResult>> HandleAsync(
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
