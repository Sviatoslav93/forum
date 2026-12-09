using Forum.BuildingBlocks.Domain;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// The reported user's valid reporter count met the blocking threshold, for the first and only time.
/// Leaves Moderation as UserReportThresholdReached, which Identity acts on.
/// </summary>
public sealed record ThresholdReached(UserId UserId, int ValidReporterCount, int Threshold, DateTimeOffset At)
    : IDomainEvent;
