using FunctionalPrimitives;
using FunctionalPrimitives.Monads.Results;

namespace Forum.BuildingBlocks.Application;

/// <summary>Handles <typeparamref name="TCommand"/>. Expected failures come back as a failed result.</summary>
public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

/// <summary>Handles a <typeparamref name="TCommand"/> that returns no value.</summary>
public interface ICommandHandler<in TCommand> : ICommandHandler<TCommand, Unit>
    where TCommand : ICommand;
