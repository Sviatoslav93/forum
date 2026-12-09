using Forum.BuildingBlocks.Domain;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>A pending report was assessed: it is now valid or rejected. Stays inside Moderation.</summary>
public sealed record ReportAssessed(ReportId ReportId, UserId ReportedUserId, ReportStatus Status) : IDomainEvent;
