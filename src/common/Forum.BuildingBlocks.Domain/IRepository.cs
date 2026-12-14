namespace Forum.BuildingBlocks.Domain;

/// <summary>
/// Loads and stages one kind of aggregate. It never saves: the caller saves through <see cref="UnitOfWork"/>.
/// </summary>
public interface IRepository<T>
    where T : IAggregateRoot
{
    IUnitOfWork UnitOfWork { get; }
}
