namespace Forum.BuildingBlocks.Domain;

/// <summary>
/// Saves the changes staged through a context's repositories in one transaction. A service's DbContext implements
/// it, so the aggregates and the outbox rows for their events are saved together.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Saves the staged changes in one transaction.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// As <see cref="SaveChangesAsync"/>, but a concurrent save (a stale version or a duplicate key) is not an error:
    /// it returns false and forgets the staged changes, so the caller can load again and retry.
    /// </summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default);
}
