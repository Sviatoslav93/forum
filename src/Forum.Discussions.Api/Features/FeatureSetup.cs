using Forum.BuildingBlocks.Application;
using Forum.BuildingBlocks.Messaging;
using Forum.Contracts.Identity;
using Forum.Discussions.Api.Domain.Posts;
using Forum.Discussions.Api.Features.CountMyPosts;
using Forum.Discussions.Api.Features.CreatePost;
using Forum.Discussions.Api.Features.ListPosts;
using Forum.Discussions.Api.Features.OnUserBlocked;
using Forum.Discussions.Api.Infrastructure.Persistence;

namespace Forum.Discussions.Api.Features;

// Every slice in one place: its handler or consumer, and its endpoint.
public static class FeatureSetup
{
    public static WebApplicationBuilder AddFeatures(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddScoped<ICommandHandler<CreatePostCommand, PostId>, CreatePostHandler>();
        builder.Services.AddScoped<IQueryHandler<ListPostsQuery, PostsPage>, ListPostsHandler>();
        builder.Services.AddScoped<IQueryHandler<CountMyPostsQuery, MyPostCount>, CountMyPostsHandler>();

        // Publishes PostCreated from the outbox; consumes Identity's UserBlocked from the queue "discussions".
        builder.AddMessaging<DiscussionsDbContext>("discussions").Consume<UserBlocked, UserBlockedConsumer>();
        return builder;
    }

    // Logged-in users only, for reading too: the forum is for its members.
    public static IEndpointRouteBuilder MapFeatures(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/posts")
            .RequireAuthorization()
            .WithTags("Posts")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .MapCreatePost()
            .MapListPosts()
            .MapCountMyPosts();
        return app;
    }
}
