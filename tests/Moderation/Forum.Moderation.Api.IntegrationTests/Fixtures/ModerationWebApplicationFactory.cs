using System.Net.Http.Headers;
using Forum.BuildingBlocks.Messaging;
using Forum.BuildingBlocks.Messaging.Consumers;
using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Contracts;
using Forum.Contracts.Discussions;
using Forum.Moderation.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Forum.Moderation.Api.IntegrationTests.Fixtures;

// The real service against a fresh database. Tokens come from TestTokens instead of the identity server.
public sealed class ModerationWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public ModerationWebApplicationFactory(string containerConnectionString)
    {
        _connectionString = new NpgsqlConnectionStringBuilder(containerConnectionString)
        {
            Database = $"moderation_test_{Guid.NewGuid():N}",
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development: migrations run on startup.
        builder.UseEnvironment("Development");
        builder.UseSetting($"ConnectionStrings:{DbSetup.ConnectionStringName}", _connectionString);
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
            .ServiceProvider.GetRequiredService<IntegrationEventDispatcher<ModerationDbContext>>()
            .DispatchAsync(integrationEvent, CancellationToken.None);
        result.IsSuccess.ShouldBeTrue();
    }

    public async Task<List<OutboxMessage>> OutboxMessagesAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<ModerationDbContext>()
            .OutboxMessages.AsNoTracking()
            .OrderBy(m => m.OccurredAt)
            .ToListAsync();
    }

    /// <summary>A post by this author, as Moderation learns about it: through PostCreated.</summary>
    public async Task<Guid> PostByAsync(Guid authorId, string content = "Buy cheap pills")
    {
        var postId = Guid.CreateVersion7();
        var now = DateTimeOffset.UtcNow;
        await DeliverAsync(new PostCreated(Guid.CreateVersion7(), now, postId, authorId, content, now));
        return postId;
    }

    public async Task DeleteDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ModerationDbContext>().Database.EnsureDeletedAsync();
    }
}
