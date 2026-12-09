using Forum.BuildingBlocks.Application;
using Forum.Contracts.Moderation;
using FunctionalPrimitives;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Identity.Api.Accounts.BlockAccount;

/// <summary>
/// Moderation decided that enough users reported someone: Identity blocks the account. An unknown user is a
/// failed result, which dead-letters the message for someone to look at.
/// </summary>
public sealed class BlockAccountOnThresholdConsumer(ICommandHandler<BlockAccountCommand> blockAccount)
    : IIntegrationEventConsumer<UserReportThresholdReached>
{
    public Task<Result<Unit>> HandleAsync(
        UserReportThresholdReached integrationEvent,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return blockAccount.HandleAsync(new BlockAccountCommand(integrationEvent.UserId), cancellationToken);
    }
}
