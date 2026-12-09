using Forum.BuildingBlocks.Messaging;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

public static class DbSetup
{
    // Aspire injects the connection string under the database resource's name.
    public const string ConnectionStringName = "moderation-db";

    public static WebApplicationBuilder AddModerationDb(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddOutboxDbContext<ModerationDbContext, ModerationIntegrationEvents>(ConnectionStringName);

        builder.Services.AddScoped<IReportedUsers, ReportedUsers>();
        builder.Services.AddScoped<IPostSnapshots, PostSnapshots>();
        builder.Services.AddScoped<IBlockedUsers, BlockedUsers>();
        return builder;
    }
}
