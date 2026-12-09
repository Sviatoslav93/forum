using System.Security.Claims;
using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Infrastructure.Auth;
using Forum.Moderation.Api.Infrastructure.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Forum.Moderation.Api.Features.FileReport;

// POST /api/reports { "postId": "...", "category": "Spam", "text": "..." } → 201 { "id": "..." }
public static class FileReportEndpoint
{
    public sealed record FileReportRequest(Guid? PostId, string? Category, string? Text);

    public sealed record FileReportResponse(Guid Id);

    public static RouteGroupBuilder MapFileReport(this RouteGroupBuilder reports)
    {
        ArgumentNullException.ThrowIfNull(reports);
        reports
            .MapPost("", HandleAsync)
            .WithName("FileReport")
            .WithSummary("Report the author of a post")
            .WithDescription(
                "Files a report by the token's user about the author of the cited post. category: Spam, "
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
        Results<Created<FileReportResponse>, UnauthorizedHttpResult, ProblemHttpResult>
    > HandleAsync(
        FileReportRequest request,
        ClaimsPrincipal user,
        ICommandHandler<FileReportCommand, ReportId> handler,
        CancellationToken cancellationToken
    )
    {
        // A valid token without a usable "sub" did not come from our identity server.
        if (user.FindUserId() is not { } reporterId)
        {
            return TypedResults.Unauthorized();
        }

        var result = await handler.HandleAsync(
            new FileReportCommand(reporterId, request.PostId, request.Category, request.Text),
            cancellationToken
        );

        // No location: a single report is not exposed on its own.
        return result.IsSuccess
            ? TypedResults.Created((string?)null, new FileReportResponse(result.Value.Value))
            : result.Errors.ToProblem();
    }
}
