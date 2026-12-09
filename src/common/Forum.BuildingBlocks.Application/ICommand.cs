using FunctionalPrimitives;

namespace Forum.BuildingBlocks.Application;

/// <summary>A request to change state that returns <typeparamref name="TResponse"/> on success.</summary>
public interface ICommand<TResponse>;

/// <summary>A request to change state that returns no value on success.</summary>
public interface ICommand : ICommand<Unit>;
