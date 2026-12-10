namespace Forum.Contracts.Moderation;

/// <summary>
/// A user submitted a report that waits for assessment against the forum rules. Moderation publishes it only when
/// AI assessment is on, and consumes it itself to assess the report; a separate assessment service could
/// take it over.
/// </summary>
public sealed record ReportSubmitted(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid ReportId,
    Guid ReportedUserId,
    Guid PostId
) : IIntegrationEvent;
