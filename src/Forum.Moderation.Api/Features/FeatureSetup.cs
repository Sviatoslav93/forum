using Forum.BuildingBlocks.Application;
using Forum.BuildingBlocks.Messaging;
using Forum.Contracts.Discussions;
using Forum.Contracts.Identity;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Features.FileReport;
using Forum.Moderation.Api.Features.GetReportedUser;
using Forum.Moderation.Api.Features.OnPostCreated;
using Forum.Moderation.Api.Features.OnUserBlocked;
using Forum.Moderation.Api.Infrastructure.Persistence;

namespace Forum.Moderation.Api.Features;

// Every slice in one place: its handler or consumer, and its endpoint.
public static class FeatureSetup
{
    public static WebApplicationBuilder AddFeatures(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Moderation:BlockThreshold, checked at startup: a bad value stops the service instead of blocking
        // the wrong users.
        var threshold = builder.Configuration.GetValue("Moderation:BlockThreshold", 5);
        var policy = ReportingPolicy.Create(threshold);
        builder.Services.AddSingleton(
            policy.IsSuccess ? policy.Value : throw new InvalidOperationException(policy.Errors[0].Message)
        );

        builder.Services.AddScoped<ICommandHandler<FileReportCommand, ReportId>, FileReportHandler>();
        builder.Services.AddScoped<IQueryHandler<GetReportedUserQuery, ReportedUserView>, GetReportedUserHandler>();

        // Publishes UserReportThresholdReached from the outbox; consumes PostCreated and UserBlocked from
        // the queue "moderation".
        builder
            .AddMessaging<ModerationDbContext>("moderation")
            .Consume<PostCreated, PostCreatedConsumer>()
            .Consume<UserBlocked, UserBlockedConsumer>();
        return builder;
    }

    // Logged-in users only.
    public static IEndpointRouteBuilder MapFeatures(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/reports")
            .RequireAuthorization()
            .WithTags("Reports")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .MapFileReport()
            .MapGetReportedUser();
        return app;
    }
}
