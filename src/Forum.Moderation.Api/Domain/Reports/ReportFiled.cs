using Forum.BuildingBlocks.Domain;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// A reporter filed a report. A pending one leaves Moderation as the integration event ReportFiled, which
/// starts its assessment; a report that is valid at once stays inside.
/// </summary>
public sealed record ReportFiled(
    ReportId ReportId,
    UserId ReporterId,
    UserId ReportedUserId,
    PostId PostId,
    ReportStatus Status
) : IDomainEvent;
