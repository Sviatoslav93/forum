using Forum.BuildingBlocks.Domain;

namespace Forum.Moderation.Api.Domain;

/// <summary>
/// A person, as Identity knows them: the token's "sub". Here a user is a reporter or a reported user;
/// Moderation does not model accounts.
/// </summary>
public readonly record struct UserId(Guid Value) : IStronglyTypedId<UserId>
{
    public static UserId From(Guid value) => new(value);
}
