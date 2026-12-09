using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Infrastructure.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Forum.Moderation.Api.Features.GetReportedUser;

// GET /api/reports/users/{userId} → 200 { userId, validReporterCount, blockThreshold, thresholdReachedAt, reports }
public static class GetReportedUserEndpoint
{
    public static RouteGroupBuilder MapGetReportedUser(this RouteGroupBuilder reports)
    {
        ArgumentNullException.ThrowIfNull(reports);
        reports
            .MapGet("/users/{userId:guid}", HandleAsync)
            .WithName("GetReportedUser")
            .WithSummary("Get the reports about a user")
            .WithDescription(
                "The reports about a user (without their reporters), the number of distinct reporters whose "
                    + "report counts, the blocking threshold, and when it was reached. 404 if nobody has "
                    + "reported the user. Meant for customer support; the prototype has no support role yet, "
                    + "so any signed-in user may call it."
            )
            .ProducesProblem(StatusCodes.Status404NotFound);
        return reports;
    }

    private static async Task<Results<Ok<ReportedUserView>, ProblemHttpResult>> HandleAsync(
        Guid userId,
        IQueryHandler<GetReportedUserQuery, ReportedUserView> handler,
        CancellationToken cancellationToken
    )
    {
        var result = await handler.HandleAsync(new GetReportedUserQuery(userId), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }
}
