using Forum.BuildingBlocks.Domain;

namespace Forum.Discussions.Api.Domain.Posts;

/// <summary>The write side's store of posts. Reads (the post list) query the database directly.</summary>
public interface IPostRepository : IRepository<Post>
{
    /// <summary>Stages a new post; <see cref="IRepository{T}.UnitOfWork"/> saves it with the events it raised.</summary>
    Post Add(Post post);
}
