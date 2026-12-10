namespace Forum.Contracts.Discussions;

/// <summary>
/// Discussions published a post. Moderation keeps a snapshot of it, so a report can check that the post it
/// cites was written by the reported user, and keep that evidence after the post is gone.
/// </summary>
/// <param name="AuthorName">The author's display name when the post was written. Added later, so it is optional:
/// events published before it was added have none.</param>
public sealed record PostCreated(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid PostId,
    Guid AuthorId,
    string Content,
    DateTimeOffset CreatedAt,
    string? AuthorName = null
) : IIntegrationEvent;
