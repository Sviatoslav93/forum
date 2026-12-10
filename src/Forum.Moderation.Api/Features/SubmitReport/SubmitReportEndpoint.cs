using System.Security.Claims;
using Forum.BuildingBlocks.Api.Http;
using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Forum.Moderation.Api.Features.SubmitReport;

// POST /api/reports { "postId": "...", "category": "Spam", "text": "..." } → 201 { "id": "..." }
public static class SubmitReportEndpoint
{
    public sealed record SubmitReportRequest(Guid? PostId, string? Category, string? Text);

    public sealed record SubmitReportResponse(Guid Id);

    public static RouteGroupBuilder MapSubmitReport(this RouteGroupBuilder reports)
    {
        ArgumentNullException.ThrowIfNull(reports);
        reports
            .MapPost("", HandleAsync)
            .WithName("SubmitReport")
            .WithSummary("Report the author of a post")
            .WithDescription(
                "Submits a report by the token's user about the author of the cited post. category: Spam, "
                    + "Harassment, HateSpeech or Other; text: 1-500 characters. A user can report another user "
                    + "only once, whatever post they cite: a second report is 409. 404 if Moderation does not "
                    + "know the post (yet). 403 if the reporter is blocked."
            )
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        return reports;
    }

    private static async Task<
        Results<Created<SubmitReportResponse>, UnauthorizedHttpResult, ProblemHttpResult>
    > HandleAsync(
        SubmitReportRequest request,
        ClaimsPrincipal user,
        ICommandHandler<SubmitReportCommand, ReportId> handler,
        CancellationToken cancellationToken
    )
    {
        // A valid token without a usable "sub" did not come from our identity server.
        if (user.FindUserId() is not { } reporterId)
        {
            return TypedResults.Unauthorized();
        }

        var result = await handler.HandleAsync(
            new SubmitReportCommand(reporterId, request.PostId, request.Category, request.Text),
            cancellationToken
        );

        // No location: a single report is not exposed on its own.
        return result.IsSuccess
            ? TypedResults.Created((string?)null, new SubmitReportResponse(result.Value.Value))
            : result.Errors.ToProblem();
    }
}
