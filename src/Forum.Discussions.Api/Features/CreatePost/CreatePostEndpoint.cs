using System.Security.Claims;
using Forum.BuildingBlocks.Api.Auth;
using Forum.BuildingBlocks.Api.Http;
using Forum.BuildingBlocks.Application;
using Forum.Discussions.Api.Domain.Posts;
using Forum.Discussions.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Forum.Discussions.Api.Features.CreatePost;

// POST /api/posts { "content": "..." } → 201 { "id": "..." }
public static class CreatePostEndpoint
{
    public sealed record CreatePostRequest(string? Content);

    public sealed record CreatePostResponse(Guid Id);

    public static RouteGroupBuilder MapCreatePost(this RouteGroupBuilder posts)
    {
        ArgumentNullException.ThrowIfNull(posts);
        posts
            .MapPost("", HandleAsync)
            .WithName("CreatePost")
            .WithSummary("Create a post")
            .WithDescription("Publishes a post by the token's user. Content is 1-5000 characters, not only whitespace.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        return posts;
    }

    private static async Task<
        Results<Created<CreatePostResponse>, UnauthorizedHttpResult, ProblemHttpResult>
    > HandleAsync(
        CreatePostRequest request,
        ClaimsPrincipal user,
        ICommandHandler<CreatePostCommand, PostId> handler,
        CancellationToken cancellationToken
    )
    {
        // A valid token without a usable "sub" did not come from our identity server.
        if (user.FindUserId() is not { } authorId)
        {
            return TypedResults.Unauthorized();
        }

        var result = await handler.HandleAsync(
            new CreatePostCommand(authorId, user.FindName(), request.Content),
            cancellationToken
        );

        // No location: there is no single-post endpoint yet.
        return result.IsSuccess
            ? TypedResults.Created((string?)null, new CreatePostResponse(result.Value.Value))
            : result.Errors.ToProblem();
    }
}
