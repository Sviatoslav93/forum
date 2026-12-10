using Forum.BuildingBlocks.Domain;

namespace Forum.Discussions.Api.Domain.Posts;

/// <summary>
/// A post was published. Saved to the outbox as the integration event of the same name
/// (Forum.Contracts.Discussions.PostCreated) in the same transaction as the post.
/// </summary>
public sealed record PostCreated(
    PostId PostId,
    UserId AuthorId,
    AuthorName AuthorName,
    PostContent Content,
    DateTimeOffset CreatedAt
) : IDomainEvent;
