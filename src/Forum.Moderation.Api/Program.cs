using Forum.BuildingBlocks.Api;
using Forum.BuildingBlocks.Api.Http;
using Forum.Moderation.Api.Features;
using Forum.Moderation.Api.Infrastructure.Persistence;
using Forum.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddForumApi(
    new ForumApiDescription(
        "Forum Moderation API",
        "Reports about users, and how close each reported user is to being blocked. Every endpoint needs an access token from Identity (audience forum-api).",
        DbSetup.ConnectionStringName
    )
);
builder.AddModerationDb();
builder.AddFeatures();

var app = builder.Build();

app.MapDefaultEndpoints();
await app.MigrateInDevelopmentAsync<ModerationDbContext>();
app.UseForumApi();
app.MapFeatures();
app.MapForumOpenApi();

await app.RunAsync();

public partial class Program;
