using Forum.BuildingBlocks.Application;

namespace Forum.Identity.Api.Accounts.BlockAccount;

/// <summary>
/// Block an account for good: it can no longer log in or get a token. In the prototype the only trigger is
/// Moderation's report threshold; a moderator's decision is the target design.
/// </summary>
public sealed record BlockAccountCommand(Guid UserId) : ICommand;
