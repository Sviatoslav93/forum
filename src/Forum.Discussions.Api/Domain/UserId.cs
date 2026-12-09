using Forum.BuildingBlocks.Domain;

namespace Forum.Discussions.Api.Domain;

/// <summary>A person, as Identity knows them: the token's "sub". Discussions does not model accounts.</summary>
public readonly record struct UserId(Guid Value) : IStronglyTypedId<UserId>
{
    public static UserId From(Guid value) => new(value);
}
