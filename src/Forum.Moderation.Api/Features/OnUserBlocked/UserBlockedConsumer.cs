using Forum.BuildingBlocks.Application;
using Forum.Contracts.Identity;
using Forum.Moderation.Api.Domain;
using FunctionalPrimitives;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.Features.OnUserBlocked;

/// <summary>
/// Identity blocked a user: from now on they may not submit reports. The reports they submitted before still
/// count. Blocking is idempotent, so a redelivery is harmless.
/// </summary>
public sealed class UserBlockedConsumer(IBlockedUsers blockedUsers) : IIntegrationEventConsumer<UserBlocked>
{
    public async Task<Result<Unit>> HandleAsync(UserBlocked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        await blockedUsers.BlockAsync(
            UserId.From(integrationEvent.UserId),
            integrationEvent.OccurredAt,
            cancellationToken
        );
        return Unit.Value;
    }
}
