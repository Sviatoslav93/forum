namespace Forum.Contracts.Identity;

/// <summary>
/// Identity blocked a user's account. Each context reacts in its own way: Discussions stops the user from
/// creating posts, Moderation from submitting reports.
/// </summary>
public sealed record UserBlocked(Guid EventId, DateTimeOffset OccurredAt, Guid UserId) : IIntegrationEvent;
