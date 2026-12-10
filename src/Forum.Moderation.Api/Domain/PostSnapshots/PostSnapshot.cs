namespace Forum.Moderation.Api.Domain.PostSnapshots;

/// <summary>
/// Moderation's own copy of a post, built from Discussions' PostCreated. A report cites one as evidence,
/// and the snapshot says who wrote it. It is kept for good, so evidence survives the post.
/// </summary>
/// <param name="AuthorName">The author's name, to show a reporter whom they reported. Null for posts Moderation
/// heard about before PostCreated carried it.</param>
public sealed record PostSnapshot(
    PostId PostId,
    UserId AuthorId,
    string Content,
    DateTimeOffset CreatedAt,
    string? AuthorName = null
);
