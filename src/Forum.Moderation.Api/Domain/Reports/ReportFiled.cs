using Forum.BuildingBlocks.Domain;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>A reporter filed a report. Stays inside Moderation.</summary>
public sealed record ReportFiled(ReportId ReportId, UserId ReporterId, UserId ReportedUserId, PostId PostId)
    : IDomainEvent;
