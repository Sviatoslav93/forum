namespace Forum.Contracts.Moderation;

/// <summary>
/// Enough distinct users have submitted valid reports about a user to reach the blocking threshold. Moderation
/// publishes this once per user. Identity reacts by blocking the account; Moderation never blocks anyone.
/// </summary>
public sealed record UserReportThresholdReached(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid UserId,
    int ValidReporterCount,
    int Threshold
) : IIntegrationEvent;
