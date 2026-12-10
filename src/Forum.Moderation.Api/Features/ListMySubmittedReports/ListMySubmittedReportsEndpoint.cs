using System.Security.Claims;
using Forum.BuildingBlocks.Api.Http;
using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Forum.Moderation.Api.Features.ListMySubmittedReports;

// GET /api/reports/submitted → 200 { items: [...] }
public static class ListMySubmittedReportsEndpoint
{
    public static RouteGroupBuilder MapListMySubmittedReports(this RouteGroupBuilder reports)
    {
        ArgumentNullException.ThrowIfNull(reports);
        reports
            .MapGet("/submitted", HandleAsync)
            .WithName("ListMySubmittedReports")
            .WithSummary("List the reports I submitted")
            .WithDescription(
                "The reports the token's user submitted, newest first: whom they reported, the cited post, "
                    + "their reason, the status (Pending, Valid or Rejected) and the verdict, if any."
            );
        return reports;
    }

    private static async Task<Results<Ok<SubmittedReportsView>, UnauthorizedHttpResult, ProblemHttpResult>> HandleAsync(
        ClaimsPrincipal user,
        IQueryHandler<ListMySubmittedReportsQuery, SubmittedReportsView> handler,
        CancellationToken cancellationToken
    )
    {
        // A valid token without a usable "sub" did not come from our identity server.
        if (user.FindUserId() is not { } reporterId)
        {
            return TypedResults.Unauthorized();
        }

        var result = await handler.HandleAsync(new ListMySubmittedReportsQuery(reporterId.Value), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Errors.ToProblem();
    }
}
