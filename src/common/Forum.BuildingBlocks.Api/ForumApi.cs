using Forum.BuildingBlocks.Api.Auth;
using Forum.BuildingBlocks.Api.Http;
using Forum.BuildingBlocks.Messaging;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Forum.BuildingBlocks.Api;

/// <summary>What a forum service's API is called and where its database is.</summary>
/// <param name="Title">The OpenAPI document's title, e.g. "Forum Moderation API".</param>
/// <param name="Description">The OpenAPI document's description.</param>
/// <param name="DatabaseConnectionStringName">The Aspire database resource the service reads.</param>
public sealed record ForumApiDescription(string Title, string Description, string DatabaseConnectionStringName);

/// <summary>
/// The parts every forum service's HTTP API shares: JWT bearer authentication against Identity, problem
/// responses, the OpenAPI spec, and the middleware pipeline. A service adds its own database and features.
/// </summary>
public static class ForumApi
{
    /// <summary>Call first: it supplies the build-time placeholder settings the later registrations read.</summary>
    public static WebApplicationBuilder AddForumApi(this WebApplicationBuilder builder, ForumApiDescription api)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(api);

        if (ForumOpenApi.IsBuildTimeGeneration)
        {
            builder.Configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [$"ConnectionStrings:{api.DatabaseConnectionStringName}"] = "Host=build-time-placeholder",
                    [$"ConnectionStrings:{MessagingSetup.ConnectionStringName}"] = "amqp://build-time-placeholder",
                    ["Auth:Authority"] = "http://build-time-placeholder/",
                }
            );
        }

        builder.Services.AddForumOpenApi(api.Title, api.Description);
        builder.AddForumAuthentication();
        builder.Services.AddProblemDetails();
        builder.Services.TryAddSingleton(TimeProvider.System);
        return builder;
    }

    /// <summary>Applies the service's migrations on start, in Development only.</summary>
    public static async Task MigrateInDevelopmentAsync<TDbContext>(this WebApplication app)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(app);

        if (app.Environment.IsDevelopment())
        {
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<TDbContext>().Database.MigrateAsync();
        }
    }

    /// <summary>Exceptions and bare status codes as problem responses, then authentication and authorization.</summary>
    public static WebApplication UseForumApi(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }
}
