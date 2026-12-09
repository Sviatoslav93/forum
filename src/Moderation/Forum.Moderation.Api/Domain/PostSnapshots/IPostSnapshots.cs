namespace Forum.Moderation.Api.Domain.PostSnapshots;

/// <summary>The posts Moderation has heard about (a local copy fed by PostCreated).</summary>
public interface IPostSnapshots
{
    Task<PostSnapshot?> FindAsync(PostId postId, CancellationToken cancellationToken);

    /// <summary>Idempotent: a snapshot that exists is kept as it is.</summary>
    Task AddAsync(PostSnapshot snapshot, CancellationToken cancellationToken);
}
