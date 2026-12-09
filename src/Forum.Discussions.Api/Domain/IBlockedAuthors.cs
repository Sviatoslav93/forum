namespace Forum.Discussions.Api.Domain;

/// <summary>
/// The users Identity has blocked, as far as Discussions has heard (a local copy fed by UserBlocked).
/// A blocked author may not create posts; their existing posts stay visible.
/// </summary>
public interface IBlockedAuthors
{
    Task<bool> IsBlockedAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>Idempotent: blocking a blocked author changes nothing.</summary>
    Task BlockAsync(UserId userId, DateTimeOffset blockedAt, CancellationToken cancellationToken);
}
