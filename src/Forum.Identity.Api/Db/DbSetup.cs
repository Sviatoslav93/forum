using Forum.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;

namespace Forum.Identity.Api.Db;

public static class DbSetup
{
    // Aspire injects the connection string under the database resource's name.
    public const string ConnectionStringName = "identity-db";

    public static WebApplicationBuilder AddIdentityDb(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' not found.");

        builder.Services.AddDbContext<ForumIdentityDbContext>(options =>
        {
            // Any explicit transaction must then run inside Database.CreateExecutionStrategy().
            options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure().ExcludeRelayPollsFromTraces());
            options.UseOpenIddict();
        });

        return builder;
    }
}
