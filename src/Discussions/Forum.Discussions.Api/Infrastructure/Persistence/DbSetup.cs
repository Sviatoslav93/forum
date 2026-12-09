using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Domain.Posts;
using Microsoft.EntityFrameworkCore;

namespace Forum.Discussions.Api.Infrastructure.Persistence;

public static class DbSetup
{
    // Aspire injects the connection string under the database resource's name.
    public const string ConnectionStringName = "discussions-db";

    public static WebApplicationBuilder AddDiscussionsDb(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var connectionString = builder.Configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' not found.");

        builder.Services.AddDbContext<DiscussionsDbContext>(
            (services, options) =>
                options
                    // Any explicit transaction must then run inside Database.CreateExecutionStrategy().
                    .UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure())
                    .AddInterceptors(services.GetRequiredService<OutboxInterceptor>())
        );
        builder.Services.AddSingleton<IIntegrationEventMapper, DiscussionsIntegrationEvents>();

        builder.Services.AddScoped<IPostRepository, PostRepository>();
        builder.Services.AddScoped<IBlockedAuthors, BlockedAuthors>();
        return builder;
    }
}
