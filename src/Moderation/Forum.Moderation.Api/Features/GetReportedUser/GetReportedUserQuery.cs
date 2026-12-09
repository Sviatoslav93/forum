using Forum.BuildingBlocks.Application;

namespace Forum.Moderation.Api.Features.GetReportedUser;

/// <summary>The reports about one user, and how close they are to the blocking threshold.</summary>
public sealed record GetReportedUserQuery(Guid UserId) : IQuery<ReportedUserView>;

/// <param name="ThresholdReachedAt">When the threshold was reached; null if it has not been.</param>
/// <param name="Reports">Oldest first. Reporters are left out on purpose, to protect them.</param>
public sealed record ReportedUserView(
    Guid UserId,
    int ValidReporterCount,
    int BlockThreshold,
    DateTimeOffset? ThresholdReachedAt,
    IReadOnlyList<ReportView> Reports
);

/// <param name="Category">Spam, Harassment, HateSpeech or Other.</param>
/// <param name="Status">Pending, Valid or Rejected. Only Valid reports count.</param>
public sealed record ReportView(
    Guid Id,
    Guid PostId,
    string Category,
    string Text,
    string Status,
    DateTimeOffset FiledAt
);
