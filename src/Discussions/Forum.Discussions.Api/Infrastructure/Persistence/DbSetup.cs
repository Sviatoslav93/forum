using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Domain.Posts;
using Forum.Discussions.Api.Infrastructure.Outbox;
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

        builder.Services.AddDbContext<DiscussionsDbContext>(options =>
            options
                // Any explicit transaction must then run inside Database.CreateExecutionStrategy().
                .UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure())
                .AddInterceptors(new OutboxInterceptor())
        );

        builder.Services.AddScoped<IPostRepository, PostRepository>();
        builder.Services.AddScoped<IBlockedAuthors, BlockedAuthors>();
        return builder;
    }
}
