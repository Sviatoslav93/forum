using Forum.BuildingBlocks.Application;

namespace Forum.Moderation.Api.Features.GetReportedUser;

/// <summary>The reports about one user, and how close they are to the blocking threshold.</summary>
public sealed record GetReportedUserQuery(Guid UserId) : IQuery<ReportedUserView>;

/// <param name="PendingCount">Reports still waiting for their assessment. They don't count yet.</param>
/// <param name="ThresholdReachedAt">When the threshold was reached; null if it has not been.</param>
/// <param name="Reports">Oldest first. Reporters are left out on purpose, to protect them.</param>
public sealed record ReportedUserView(
    Guid UserId,
    int ValidReporterCount,
    int PendingCount,
    int BlockThreshold,
    DateTimeOffset? ThresholdReachedAt,
    IReadOnlyList<ReportView> Reports
);

/// <param name="Category">Spam, Harassment, HateSpeech or Other.</param>
/// <param name="Status">Pending, Valid or Rejected. Only Valid reports count.</param>
/// <param name="Assessment">The verdict that made the report Valid or Rejected; null while pending, or when
/// reports are not assessed.</param>
public sealed record ReportView(
    Guid Id,
    Guid PostId,
    string Category,
    string Text,
    string Status,
    DateTimeOffset SubmittedAt,
    AssessmentView? Assessment
);

/// <param name="RuleId">The forum rule the post breaks (R1-R5); null if it breaks none.</param>
/// <param name="Rationale">Why, in a sentence or two.</param>
/// <param name="RulesVersion">The version of the forum rules the verdict was made against.</param>
public sealed record AssessmentView(
    bool Violates,
    string? RuleId,
    string Rationale,
    string RulesVersion,
    DateTimeOffset AssessedAt
);
