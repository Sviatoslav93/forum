using System.Security.Claims;
using Forum.BuildingBlocks.Api.Http;
using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Forum.Moderation.Api.Features.GetMyStanding;

// GET /api/reports/me → 200 { blocked, blockedAt, validReporterCount, pendingCount, blockThreshold,
//                              thresholdReachedAt, reports }
public static class GetMyStandingEndpoint
{
    public static RouteGroupBuilder MapGetMyStanding(this RouteGroupBuilder reports)
    {
        ArgumentNullException.ThrowIfNull(reports);
        reports
            .MapGet("/me", HandleAsync)
            .WithName("GetMyStanding")
            .WithSummary("Get my standing and the reports about me")
            .WithDescription(
                "The token's user: whether they are blocked, the number of distinct reporters whose report "
                    + "counts, the blocking threshold, and the reports about them, newest first. A report shows "
                    + "its category, status, cited post and verdict (the rule, without the rationale), but never its "
                    + "reporter or reason text. "
                    + "Zero counts and no reports if nobody has reported the user."
            );
        return reports;
    }

    private static async Task<Results<Ok<MyStandingView>, UnauthorizedHttpResult, ProblemHttpResult>> HandleAsync(
        ClaimsPrincipal user,
        IQueryHandler<GetMyStandingQuery, MyStandingView> handler,
        CancellationToken cancellationToken
    )
    {
        // A valid token without a usable "sub" did not come from our identity server.
        if (user.FindUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        var result = await handler.HandleAsync(new GetMyStandingQuery(userId.Value), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }
}
