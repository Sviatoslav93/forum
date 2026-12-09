namespace Forum.Moderation.Api.Domain.PostSnapshots;

/// <summary>
/// Moderation's own copy of a post, built from Discussions' PostCreated. A report cites one as evidence,
/// and the snapshot says who wrote it. It is kept for good, so evidence survives the post.
/// </summary>
public sealed record PostSnapshot(PostId PostId, UserId AuthorId, string Content, DateTimeOffset CreatedAt);
