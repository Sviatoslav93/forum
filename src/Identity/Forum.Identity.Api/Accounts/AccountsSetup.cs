using Forum.BuildingBlocks.Application;
using Forum.BuildingBlocks.Messaging;
using Forum.Contracts.Moderation;
using Forum.Identity.Api.Accounts.BlockAccount;
using Forum.Identity.Api.Db;

namespace Forum.Identity.Api.Accounts;

public static class AccountsSetup
{
    public static WebApplicationBuilder AddAccounts(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddScoped<ICommandHandler<BlockAccountCommand>, BlockAccountHandler>();

        // Publishes UserBlocked from the outbox; consumes Moderation's UserReportThresholdReached from the
        // queue "identity".
        builder
            .AddMessaging<ForumIdentityDbContext>("identity")
            .Consume<UserReportThresholdReached, BlockAccountOnThresholdConsumer>();
        return builder;
    }
}
