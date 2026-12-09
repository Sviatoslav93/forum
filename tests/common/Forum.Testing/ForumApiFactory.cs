using System.Net.Http.Headers;
using Forum.BuildingBlocks.Messaging;
using Forum.BuildingBlocks.Messaging.Consumers;
using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Contracts;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Forum.Testing;

/// <summary>
/// A forum service (built on Forum.BuildingBlocks.Api) running for real against a fresh database in the test
/// container. Tokens come from <see cref="TestTokens"/> instead of the identity server, and there is no broker:
/// integration events are delivered through the dispatcher.
/// </summary>
public abstract class ForumApiFactory<TProgram, TDbContext> : WebApplicationFactory<TProgram>
    where TProgram : class
    where TDbContext : DbContext
{
    private readonly string _connectionStringName;
    private readonly string _connectionString;

    /// <param name="containerConnectionString">The test container's connection string.</param>
    /// <param name="connectionStringName">The service's database connection string name.</param>
    /// <param name="databasePrefix">Prefix of the fresh database's name, e.g. "moderation_test".</param>
    protected ForumApiFactory(string containerConnectionString, string connectionStringName, string databasePrefix)
    {
        _connectionStringName = connectionStringName;
        _connectionString = new NpgsqlConnectionStringBuilder(containerConnectionString)
        {
            Database = $"{databasePrefix}_{Guid.NewGuid():N}",
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Development: migrations run on startup.
        builder.UseEnvironment("Development");
        builder.UseSetting($"ConnectionStrings:{_connectionStringName}", _connectionString);
        builder.UseSetting("Auth:Authority", TestTokens.Issuer);
        // Never connected to: the relay and the consumer host are taken out below.
        builder.UseSetting($"ConnectionStrings:{MessagingSetup.ConnectionStringName}", "amqp://localhost");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveMessagingHostedServices();
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                // Validate against the test key; never fetch the authority's metadata.
                options.ConfigurationManager = null;
                options.TokenValidationParameters.ValidIssuer = TestTokens.Issuer;
                options.TokenValidationParameters.IssuerSigningKey = TestTokens.SigningKey;
            });
        });
    }

    /// <summary>A client that calls the API as this user.</summary>
    public HttpClient CreateClientFor(Guid userId, string name = "alice@forum.test")
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            TestTokens.For(userId, name)
        );
        return client;
    }

    /// <summary>
    /// Delivers an integration event the way the consumer host does: through the dispatcher and its inbox,
    /// in a fresh scope.
    /// </summary>
    public async Task DeliverAsync<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent
    {
        await using var scope = Services.CreateAsyncScope();
        var result = await scope
            .ServiceProvider.GetRequiredService<IntegrationEventDispatcher<TDbContext>>()
            .DispatchAsync(integrationEvent, CancellationToken.None);
        result.IsSuccess.ShouldBeTrue();
    }

    public async Task<List<OutboxMessage>> OutboxMessagesAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<TDbContext>()
            .Set<OutboxMessage>()
            .AsNoTracking()
            .OrderBy(m => m.OccurredAt)
            .ToListAsync();
    }

    public async Task DeleteDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TDbContext>().Database.EnsureDeletedAsync();
    }
}
