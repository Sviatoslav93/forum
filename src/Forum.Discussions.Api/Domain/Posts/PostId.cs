using Forum.BuildingBlocks.Domain;

namespace Forum.Discussions.Api.Domain.Posts;

/// <summary>
/// A Guid v7: IDs grow with creation time, so the newest posts have the greatest IDs and the post list
/// pages by ID alone.
/// </summary>
public readonly record struct PostId(Guid Value) : IStronglyTypedId<PostId>
{
    public static PostId New() => new(Guid.CreateVersion7());

    public static PostId From(Guid value) => new(value);
}
