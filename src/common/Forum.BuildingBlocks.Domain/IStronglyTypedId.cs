namespace Forum.BuildingBlocks.Domain;

/// <summary>
/// An identifier that wraps a <see cref="Guid"/> in its own type, so IDs of different entities cannot be mixed up.
/// </summary>
/// <typeparam name="TSelf">The implementing ID type.</typeparam>
public interface IStronglyTypedId<TSelf>
    where TSelf : IStronglyTypedId<TSelf>
{
    Guid Value { get; }

    static abstract TSelf From(Guid value);
}
