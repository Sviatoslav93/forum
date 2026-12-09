using Forum.BuildingBlocks.Application;
using Forum.Contracts.Identity;
using Forum.Discussions.Api.Domain.Posts;
using Forum.Discussions.Api.Features.CreatePost;
using Forum.Discussions.Api.Features.ListPosts;
using Forum.Discussions.Api.Features.OnUserBlocked;

namespace Forum.Discussions.Api.Features;

// Every slice in one place: its handler or consumer, and its endpoint.
public static class FeatureSetup
{
    public static IServiceCollection AddFeatures(this IServiceCollection services)
    {
        services.AddScoped<ICommandHandler<CreatePostCommand, PostId>, CreatePostHandler>();
        services.AddScoped<IQueryHandler<ListPostsQuery, PostsPage>, ListPostsHandler>();

        // Nothing delivers events yet: the RabbitMQ consumer that calls this comes with the broker.
        services.AddScoped<IIntegrationEventConsumer<UserBlocked>, UserBlockedConsumer>();
        return services;
    }

    // Logged-in users only, for reading too: the forum is for its members.
    public static IEndpointRouteBuilder MapFeatures(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/posts")
            .RequireAuthorization()
            .WithTags("Posts")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .MapCreatePost()
            .MapListPosts();
        return app;
    }
}
