namespace Forum.Discussions.Api.Domain.Posts;

/// <summary>The write side's store of posts. Reads (the post list) query the database directly.</summary>
public interface IPostRepository
{
    /// <summary>Saves a new post, and the events it raised, in one transaction.</summary>
    Task AddAsync(Post post, CancellationToken cancellationToken);
}
