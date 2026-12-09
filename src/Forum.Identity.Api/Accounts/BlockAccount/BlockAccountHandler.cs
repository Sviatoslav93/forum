using Forum.BuildingBlocks.Application;
using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Contracts.Identity;
using Forum.Identity.Api.Auth;
using Forum.Identity.Api.Db;
using FunctionalPrimitives;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;
using Microsoft.AspNetCore.Identity;

namespace Forum.Identity.Api.Accounts.BlockAccount;

/// <summary>
/// Blocks the account with a lockout that never ends (<see cref="AccountBlock"/>) and publishes UserBlocked,
/// so the other contexts stop the user too. Idempotent: blocking a blocked account changes nothing and
/// publishes nothing.
/// </summary>
public sealed class BlockAccountHandler(
    UserManager<IdentityUser> userManager,
    ForumIdentityDbContext db,
    TimeProvider clock
) : ICommandHandler<BlockAccountCommand>
{
    public async Task<Result<Unit>> HandleAsync(BlockAccountCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return new NotFoundError($"No account {command.UserId}.");
        }

        if (await AccountBlock.IsBlockedAsync(userManager, user))
        {
            return Unit.Value;
        }

        // The user store saves through this scope's DbContext, so the outbox message added here commits in
        // the one SaveChanges of UpdateAsync, with the lockout: the event is published if and only if the
        // block holds. (SetLockoutEnabledAsync and SetLockoutEndDateAsync would save twice.)
        db.Add(OutboxMessage.From(new UserBlocked(Guid.CreateVersion7(), clock.GetUtcNow(), command.UserId)));

        user.LockoutEnabled = true;
        user.LockoutEnd = AccountBlock.BlockedUntil;
        var blocked = await userManager.UpdateAsync(user);
        return blocked.Succeeded
            ? Unit.Value
            : new InvalidStateError(string.Join(" ", blocked.Errors.Select(e => e.Description)));
    }
}
