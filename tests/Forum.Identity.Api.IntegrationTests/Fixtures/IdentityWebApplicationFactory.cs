using Forum.BuildingBlocks.Messaging;
using Forum.BuildingBlocks.Messaging.Consumers;
using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Contracts;
using Forum.Identity.Api.Auth;
using Forum.Identity.Api.Db;
using FunctionalPrimitives;
using FunctionalPrimitives.Monads.Results;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Forum.Identity.Api.IntegrationTests.Fixtures;

// The real identity server against a fresh database. The BFF client and the demo users come
// from appsettings.Development.json (redirect URIs on http://localhost:5200), plus the secret below.
public sealed class IdentityWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string ClientId = "forum-bff";
    public const string ClientSecret = "test-secret";
    public const string RedirectUri = "http://localhost:5200/signin-oidc";
    public const string PostLogoutRedirectUri = "http://localhost:5200/";
    public const string ApiAudience = "forum-api";

    private readonly string _connectionString;

    public IdentityWebApplicationFactory(string containerConnectionString)
    {
        _connectionString = new NpgsqlConnectionStringBuilder(containerConnectionString)
        {
            Database = $"identity_test_{Guid.NewGuid():N}",
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development: migrations run on startup, development signing keys, http allowed, demo users.
        builder.UseEnvironment("Development");
        builder.UseSetting($"ConnectionStrings:{DbSetup.ConnectionStringName}", _connectionString);
        builder.UseSetting("Identity:Clients:Bff:ClientSecret", ClientSecret);
        // Never connected to: the relay and the consumer host are taken out below.
        builder.UseSetting($"ConnectionStrings:{MessagingSetup.ConnectionStringName}", "amqp://localhost");
        builder.ConfigureTestServices(services => services.RemoveMessagingHostedServices());
    }

    /// <summary>
    /// Delivers an integration event the way the consumer host does: through the dispatcher and its inbox,
    /// in a fresh scope.
    /// </summary>
    public async Task<Result<Unit>> DeliverAsync<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<IntegrationEventDispatcher<ForumIdentityDbContext>>()
            .DispatchAsync(integrationEvent, CancellationToken.None);
    }

    public async Task<List<OutboxMessage>> OutboxMessagesAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<ForumIdentityDbContext>()
            .Set<OutboxMessage>()
            .AsNoTracking()
            .OrderBy(m => m.OccurredAt)
            .ToListAsync();
    }

    // A browser: keeps cookies, doesn't follow redirects (tests inspect each one).
    public HttpClient CreateBrowser() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    public async Task<IdentityUser?> FindUserAsync(string email)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().FindByEmailAsync(email);
    }

    // Sets the block directly, without the BlockAccount command and its event (see AccountBlock).
    public async Task BlockAsync(string email)
    {
        await using var scope = Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = await userManager.FindByEmailAsync(email)
            ?? throw new InvalidOperationException($"No user {email}.");
        (await userManager.SetLockoutEndDateAsync(user, AccountBlock.BlockedUntil)).Succeeded.ShouldBeTrue();
    }

    public async Task<bool> IsLockedOutAsync(string email)
    {
        await using var scope = Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = await userManager.FindByEmailAsync(email)
            ?? throw new InvalidOperationException($"No user {email}.");
        return await userManager.IsLockedOutAsync(user);
    }

    public async Task DeleteDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ForumIdentityDbContext>().Database.EnsureDeletedAsync();
    }
}
