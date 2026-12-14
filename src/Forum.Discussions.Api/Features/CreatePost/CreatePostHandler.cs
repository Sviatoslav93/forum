using Forum.BuildingBlocks.Application;
using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Domain.Posts;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Discussions.Api.Features.CreatePost;

public sealed class CreatePostHandler(IPostRepository posts, IBlockedAuthors blockedAuthors, TimeProvider clock)
    : ICommandHandler<CreatePostCommand, PostId>
{
    public async Task<Result<PostId>> HandleAsync(CreatePostCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // A blocked user's token stays valid until it expires (up to an hour), so the block is
        // enforced here too, from the copy of Identity's blocks that UserBlocked keeps up to date.
        if (await blockedAuthors.IsBlockedAsync(command.AuthorId, cancellationToken))
        {
            return new ForbiddenError("Blocked users cannot create posts.");
        }

        var authorName = AuthorName.Create(command.AuthorName);
        var content = PostContent.Create(command.Content);
        if (authorName.IsFailure || content.IsFailure)
        {
            return Result.Failure<PostId>([.. authorName.Errors, .. content.Errors]);
        }

        var post = Post.Create(command.AuthorId, authorName.Value, content.Value, clock.GetUtcNow());
        posts.Add(post);
        await posts.UnitOfWork.SaveChangesAsync(cancellationToken);
        return post.Id;
    }
}
