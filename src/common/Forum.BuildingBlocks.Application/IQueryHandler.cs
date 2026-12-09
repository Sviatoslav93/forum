using FunctionalPrimitives.Monads.Results;

namespace Forum.BuildingBlocks.Application;

/// <summary>Handles <typeparamref name="TQuery"/>. Expected failures come back as a failed result.</summary>
public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
