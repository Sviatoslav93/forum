using System.Reflection;
using Forum.BuildingBlocks.Messaging;
using Forum.Moderation.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace Forum.Moderation.Api.Infrastructure.Http;

// The OpenAPI spec is generated from the endpoints. The build writes it to openapi.json (committed, checked
// in CI); in Development the service also serves it at /openapi/v1.json, with a Scalar page at /scalar.
public static class OpenApiSetup
{
    private const string BearerScheme = "Bearer";

    // At build time the spec generator (GetDocument.Insider) runs Program up to Build(), without the
    // settings Aspire injects. The services must still be registered, or minimal APIs would read handler
    // parameters as the request body; so required settings get placeholders that are never used.
    private static bool IsBuildTimeGeneration => Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

    public static WebApplicationBuilder AddModerationOpenApi(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (IsBuildTimeGeneration)
        {
            builder.Configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [$"ConnectionStrings:{DbSetup.ConnectionStringName}"] = "Host=build-time-placeholder",
                    [$"ConnectionStrings:{MessagingSetup.ConnectionStringName}"] = "amqp://build-time-placeholder",
                    ["Auth:Authority"] = "http://build-time-placeholder/",
                }
            );
        }

        builder.Services.AddOpenApi(options =>
        {
            // 3.1 rather than the 3.2 default: most client generators do not read 3.2 yet.
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
            options.AddDocumentTransformer(
                (document, _, _) =>
                {
                    document.Info = new OpenApiInfo
                    {
                        Title = "Forum Moderation API",
                        Version = "v1",
                        Description =
                            "Reports about users, and how close each reported user is to being blocked. Every endpoint needs an "
                            + "access token from Identity "
                            + "(audience forum-api).",
                    };
                    document.Components ??= new OpenApiComponents();
                    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                    document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.Http,
                        Scheme = "bearer",
                        BearerFormat = "JWT",
                        Description = "Access token issued by Identity, as forwarded by the BFF.",
                    };
                    return Task.CompletedTask;
                }
            );

            // Only endpoints that require authorization get the bearer requirement.
            options.AddOperationTransformer(
                (operation, context, _) =>
                {
                    if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any())
                    {
                        operation.Security ??= [];
                        operation.Security.Add(
                            new OpenApiSecurityRequirement
                            {
                                [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = [],
                            }
                        );
                    }

                    return Task.CompletedTask;
                }
            );
        });
        return builder;
    }

    public static WebApplication MapModerationOpenApi(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        return app;
    }
}
