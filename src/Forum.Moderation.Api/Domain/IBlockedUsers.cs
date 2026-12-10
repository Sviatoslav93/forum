namespace Forum.Moderation.Api.Domain;

/// <summary>
/// The users Identity has blocked, as far as Moderation has heard (a local copy fed by UserBlocked).
/// A blocked user may not submit reports. Reports they submitted before the block still count.
/// </summary>
public interface IBlockedUsers
{
    Task<bool> IsBlockedAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>Idempotent: blocking a blocked user changes nothing.</summary>
    Task BlockAsync(UserId userId, DateTimeOffset blockedAt, CancellationToken cancellationToken);
}
