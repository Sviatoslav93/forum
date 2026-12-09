using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using Microsoft.EntityFrameworkCore;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

public static class DbSetup
{
    // Aspire injects the connection string under the database resource's name.
    public const string ConnectionStringName = "moderation-db";

    public static WebApplicationBuilder AddModerationDb(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var connectionString = builder.Configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' not found.");

        builder.Services.AddDbContext<ModerationDbContext>(
            (services, options) =>
                options
                    // Any explicit transaction must then run inside Database.CreateExecutionStrategy().
                    .UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure())
                    .AddInterceptors(services.GetRequiredService<OutboxInterceptor>())
        );
        builder.Services.AddSingleton<IIntegrationEventMapper, ModerationIntegrationEvents>();

        builder.Services.AddScoped<IReportedUsers, ReportedUsers>();
        builder.Services.AddScoped<IPostSnapshots, PostSnapshots>();
        builder.Services.AddScoped<IBlockedUsers, BlockedUsers>();
        return builder;
    }
}
