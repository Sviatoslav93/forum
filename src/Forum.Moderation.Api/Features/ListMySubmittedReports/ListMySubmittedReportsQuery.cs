using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Features.GetReportedUser;

namespace Forum.Moderation.Api.Features.ListMySubmittedReports;

/// <summary>The reports the caller submitted, with what became of them.</summary>
public sealed record ListMySubmittedReportsQuery(Guid ReporterId) : IQuery<SubmittedReportsView>;

/// <param name="Items">Newest first. Not paged: a reporter has at most one report per reported user.</param>
public sealed record SubmittedReportsView(IReadOnlyList<SubmittedReportView> Items);

/// <param name="Category">Spam, Harassment, HateSpeech or Other.</param>
/// <param name="Text">The reporter's own reason.</param>
/// <param name="Status">Pending, Valid or Rejected.</param>
/// <param name="Assessment">The verdict; null while pending, or when reports are not assessed.</param>
public sealed record SubmittedReportView(
    Guid Id,
    ReportedUserRef ReportedUser,
    string Category,
    string Text,
    string Status,
    DateTimeOffset SubmittedAt,
    PostView Post,
    AssessmentView? Assessment
);

/// <param name="Name">The name on the cited post; null for posts from before Moderation kept names.</param>
public sealed record ReportedUserRef(Guid Id, string? Name);
