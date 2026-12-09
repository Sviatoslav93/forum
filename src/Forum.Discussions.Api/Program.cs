using Forum.BuildingBlocks.Api;
using Forum.BuildingBlocks.Api.Http;
using Forum.Discussions.Api.Features;
using Forum.Discussions.Api.Infrastructure.Persistence;
using Forum.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddForumApi(
    new ForumApiDescription(
        "Forum Discussions API",
        "Posts on the forum. Every endpoint needs an access token from Identity (audience forum-api).",
        DbSetup.ConnectionStringName
    )
);
builder.AddDiscussionsDb();
builder.AddFeatures();

var app = builder.Build();

app.MapDefaultEndpoints();
await app.MigrateInDevelopmentAsync<DiscussionsDbContext>();
app.UseForumApi();
app.MapFeatures();
app.MapForumOpenApi();

await app.RunAsync();

public partial class Program;
