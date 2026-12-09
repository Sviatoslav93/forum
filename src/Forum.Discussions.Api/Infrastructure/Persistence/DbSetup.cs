using Forum.BuildingBlocks.Messaging;
using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Domain.Posts;

namespace Forum.Discussions.Api.Infrastructure.Persistence;

public static class DbSetup
{
    // Aspire injects the connection string under the database resource's name.
    public const string ConnectionStringName = "discussions-db";

    public static WebApplicationBuilder AddDiscussionsDb(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddOutboxDbContext<DiscussionsDbContext, DiscussionsIntegrationEvents>(ConnectionStringName);

        builder.Services.AddScoped<IPostRepository, PostRepository>();
        builder.Services.AddScoped<IBlockedAuthors, BlockedAuthors>();
        return builder;
    }
}
