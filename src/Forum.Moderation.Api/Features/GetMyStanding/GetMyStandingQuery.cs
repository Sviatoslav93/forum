using Forum.BuildingBlocks.Application;

namespace Forum.Moderation.Api.Features.GetMyStanding;

/// <summary>The caller's own standing: whether they are blocked, and the reports about them.</summary>
public sealed record GetMyStandingQuery(Guid UserId) : IQuery<MyStandingView>;

/// <param name="BlockedAt">When Identity blocked the user, as Moderation heard it; null if not blocked.</param>
/// <param name="ValidReporterCount">Distinct reporters whose report counts toward the threshold.</param>
/// <param name="PendingCount">Reports still waiting for their assessment. They don't count yet.</param>
/// <param name="ThresholdReachedAt">When the threshold was reached; null if it has not been.</param>
/// <param name="Reports">Newest first. Empty if nobody has reported the user.</param>
public sealed record MyStandingView(
    bool Blocked,
    DateTimeOffset? BlockedAt,
    int ValidReporterCount,
    int PendingCount,
    int BlockThreshold,
    DateTimeOffset? ThresholdReachedAt,
    IReadOnlyList<ReportAboutMeView> Reports
);

/// <summary>
/// A report about the caller. It has no reporter and no reason text, on purpose: both could tell the reported
/// user who reported them. The type has no such fields, so they can't be sent by mistake.
/// </summary>
/// <param name="Category">Spam, Harassment, HateSpeech or Other.</param>
/// <param name="Status">Pending, Valid or Rejected. Only Valid reports count.</param>
/// <param name="Post">The cited post: one of the caller's own.</param>
/// <param name="Assessment">The verdict, without its rationale; null while pending, or when reports are not
/// assessed.</param>
public sealed record ReportAboutMeView(
    Guid Id,
    string Category,
    string Status,
    DateTimeOffset SubmittedAt,
    PostView Post,
    VerdictView? Assessment
);

/// <summary>
/// The verdict on a report about the caller: which rule, if any, and against which version of the rules. Its
/// rationale is left out: the language model writes it from a prompt that holds the reporter's reason, so it
/// could repeat that reason.
/// </summary>
/// <param name="RuleId">The forum rule the post breaks (R1-R5); null if it breaks none.</param>
public sealed record VerdictView(bool Violates, string? RuleId, string RulesVersion, DateTimeOffset AssessedAt);
