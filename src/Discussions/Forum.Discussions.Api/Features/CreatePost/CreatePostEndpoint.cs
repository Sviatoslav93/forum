using System.Security.Claims;
using Forum.BuildingBlocks.Application;
using Forum.Discussions.Api.Domain.Posts;
using Forum.Discussions.Api.Infrastructure.Auth;
using Forum.Discussions.Api.Infrastructure.Http;

namespace Forum.Discussions.Api.Features.CreatePost;

// POST /api/posts { "content": "..." } → 201 { "id": "..." }
public static class CreatePostEndpoint
{
    public sealed record Request(string? Content);

    public sealed record Response(Guid Id);

    public static RouteGroupBuilder MapCreatePost(this RouteGroupBuilder posts)
    {
        ArgumentNullException.ThrowIfNull(posts);
        posts.MapPost("", HandleAsync);
        return posts;
    }

    private static async Task<IResult> HandleAsync(
        Request request,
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
            ? TypedResults.Created((string?)null, new Response(result.Value.Value))
            : result.Errors.ToProblem();
    }
}
