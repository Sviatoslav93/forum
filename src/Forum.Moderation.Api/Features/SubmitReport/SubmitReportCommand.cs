using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.Reports;

namespace Forum.Moderation.Api.Features.SubmitReport;

/// <summary>
/// Submit a report about the author of a post. The reporter comes from the token, never from the request
/// body; the reported user is the cited post's author.
/// </summary>
public sealed record SubmitReportCommand(UserId ReporterId, Guid? PostId, string? Category, string? Text)
    : ICommand<ReportId>;
