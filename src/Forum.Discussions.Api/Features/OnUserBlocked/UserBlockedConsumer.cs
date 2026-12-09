using Forum.BuildingBlocks.Application;
using Forum.Contracts.Identity;
using Forum.Discussions.Api.Domain;
using FunctionalPrimitives;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Discussions.Api.Features.OnUserBlocked;

/// <summary>
/// Identity blocked a user: from now on they may not create posts here. Their existing posts stay visible.
/// Redelivery is harmless because blocking is idempotent, so no inbox is needed for this event.
/// </summary>
public sealed class UserBlockedConsumer(IBlockedAuthors blockedAuthors) : IIntegrationEventConsumer<UserBlocked>
{
    public async Task<Result<Unit>> HandleAsync(UserBlocked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        await blockedAuthors.BlockAsync(
            UserId.From(integrationEvent.UserId),
            integrationEvent.OccurredAt,
            cancellationToken
        );
        return Unit.Value;
    }
}
