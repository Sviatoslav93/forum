using Forum.BuildingBlocks.Application;
using Forum.BuildingBlocks.Messaging;
using Forum.Contracts.Discussions;
using Forum.Contracts.Identity;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Features.AssessReport;
using Forum.Moderation.Api.Features.GetMyStanding;
using Forum.Moderation.Api.Features.GetReportedUser;
using Forum.Moderation.Api.Features.ListMySubmittedReports;
using Forum.Moderation.Api.Features.OnPostCreated;
using Forum.Moderation.Api.Features.OnUserBlocked;
using Forum.Moderation.Api.Features.SubmitReport;
using Forum.Moderation.Api.Infrastructure.Assessors;
using Forum.Moderation.Api.Infrastructure.Persistence;
using ReportSubmitted = Forum.Contracts.Moderation.ReportSubmitted;

namespace Forum.Moderation.Api.Features;

// Every slice in one place: its handler or consumer, and its endpoint.
public static class FeatureSetup
{
    public static WebApplicationBuilder AddFeatures(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Moderation:BlockThreshold, checked at startup: a bad value stops the service instead of blocking
        // the wrong users. Moderation:Assessment:Enabled turns on AI assessment: a report then waits as pending
        // until a language model judges the cited post against the forum rules. The AppHost turns it on when it
        // runs the model; without it (tests, CI) every report is valid at once.
        var threshold = builder.Configuration.GetValue("Moderation:BlockThreshold", 5);
        var assessReports = builder.Configuration.GetValue("Moderation:Assessment:Enabled", false);
        var policy = ReportingPolicy.Create(threshold, assessReports);
        builder.Services.AddSingleton(
            policy.IsSuccess ? policy.Value : throw new InvalidOperationException(policy.Errors[0].Message)
        );

        builder.Services.AddScoped<ICommandHandler<SubmitReportCommand, ReportId>, SubmitReportHandler>();
        builder.Services.AddScoped<IQueryHandler<GetReportedUserQuery, ReportedUserView>, GetReportedUserHandler>();
        builder.Services.AddScoped<IQueryHandler<GetMyStandingQuery, MyStandingView>, GetMyStandingHandler>();
        builder.Services.AddScoped<
            IQueryHandler<ListMySubmittedReportsQuery, SubmittedReportsView>,
            ListMySubmittedReportsHandler
        >();

        // Publishes UserReportThresholdReached (and ReportSubmitted, with assessment on) from the outbox; consumes
        // PostCreated and UserBlocked (and its own ReportSubmitted, with assessment on) from the queue "moderation".
        var messaging = builder
            .AddMessaging<ModerationDbContext>("moderation")
            .Consume<PostCreated, PostCreatedConsumer>()
            .Consume<UserBlocked, UserBlockedConsumer>();
        if (assessReports)
        {
            builder.AddReportAssessor();
            messaging.Consume<ReportSubmitted, ReportSubmittedConsumer>();
        }

        return builder;
    }

    // Logged-in users only.
    public static IEndpointRouteBuilder MapFeatures(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/reports")
            .RequireAuthorization()
            .WithTags("Reports")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .MapSubmitReport()
            .MapGetReportedUser()
            .MapGetMyStanding()
            .MapListMySubmittedReports();
        return app;
    }
}
