using Forum.BuildingBlocks.Domain;
using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Contracts;
using Forum.Contracts.Moderation;
using Forum.Moderation.Api.Domain.Reports;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

/// <summary>
/// Which domain events leave Moderation, and in what shape. Only reaching the threshold does: ReportFiled
/// stays inside. The published shape is a contract: change it only in ways consumers can still read.
/// </summary>
internal sealed class ModerationIntegrationEvents : IIntegrationEventMapper
{
    public IIntegrationEvent? From(IDomainEvent domainEvent) =>
        domainEvent switch
        {
            ThresholdReached e => new UserReportThresholdReached(
                EventId: Guid.CreateVersion7(),
                OccurredAt: e.At,
                UserId: e.UserId.Value,
                ValidReporterCount: e.ValidReporterCount,
                Threshold: e.Threshold
            ),
            _ => null,
        };
}
