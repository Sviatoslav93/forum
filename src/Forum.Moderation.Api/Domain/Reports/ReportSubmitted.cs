using Forum.BuildingBlocks.Domain;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// A reporter submitted a report. A pending one leaves Moderation as the integration event ReportSubmitted, which
/// starts its assessment; a report that is valid at once stays inside.
/// </summary>
public sealed record ReportSubmitted(
    ReportId ReportId,
    UserId ReporterId,
    UserId ReportedUserId,
    PostId PostId,
    ReportStatus Status
) : IDomainEvent;
