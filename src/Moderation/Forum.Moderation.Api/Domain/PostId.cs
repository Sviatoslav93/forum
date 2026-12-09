using Forum.BuildingBlocks.Domain;

namespace Forum.Moderation.Api.Domain;

/// <summary>A post, as Discussions issued it. Moderation only ever holds a snapshot of one.</summary>
public readonly record struct PostId(Guid Value) : IStronglyTypedId<PostId>
{
    public static PostId From(Guid value) => new(value);
}
