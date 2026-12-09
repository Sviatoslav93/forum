namespace Forum.Contracts.Discussions;

/// <summary>
/// Discussions published a post. Moderation keeps a snapshot of it, so a report can check that the post it
/// cites was written by the reported user, and keep that evidence after the post is gone.
/// </summary>
public sealed record PostCreated(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid PostId,
    Guid AuthorId,
    string Content,
    DateTimeOffset CreatedAt
) : IIntegrationEvent;
