using System.Security.Claims;
using Forum.BuildingBlocks.Api.Http;
using Forum.BuildingBlocks.Application;
using Forum.Discussions.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Forum.Discussions.Api.Features.CountMyPosts;

// GET /api/posts/mine/count → 200 { "count": 12 }
public static class CountMyPostsEndpoint
{
    public static RouteGroupBuilder MapCountMyPosts(this RouteGroupBuilder posts)
    {
        ArgumentNullException.ThrowIfNull(posts);
        posts
            .MapGet("/mine/count", HandleAsync)
            .WithName("CountMyPosts")
            .WithSummary("Count my posts")
            .WithDescription("How many posts the token's user has published.");
        return posts;
    }

    private static async Task<Results<Ok<MyPostCount>, UnauthorizedHttpResult, ProblemHttpResult>> HandleAsync(
        ClaimsPrincipal user,
        IQueryHandler<CountMyPostsQuery, MyPostCount> handler,
        CancellationToken cancellationToken
    )
    {
        // A valid token without a usable "sub" did not come from our identity server.
        if (user.FindUserId() is not { } authorId)
        {
            return TypedResults.Unauthorized();
        }

        var result = await handler.HandleAsync(new CountMyPostsQuery(authorId.Value), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }
}
