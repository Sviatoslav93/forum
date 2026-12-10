using Forum.BuildingBlocks.Domain;
using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Contracts;
using Forum.Contracts.Moderation;
using Forum.Moderation.Api.Domain.Reports;
using DomainReportSubmitted = Forum.Moderation.Api.Domain.Reports.ReportSubmitted;
using ReportSubmitted = Forum.Contracts.Moderation.ReportSubmitted;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

/// <summary>
/// Which domain events leave Moderation, and in what shape: reaching the threshold, and a submitted report that
/// waits for assessment. A report that is valid at once stays inside: with AI assessment off nothing consumes
/// ReportSubmitted, and an event no queue is bound to would stay in the outbox. The published shape is a contract:
/// change it only in ways consumers can still read.
/// </summary>
internal sealed class ModerationIntegrationEvents(TimeProvider clock) : IIntegrationEventMapper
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
            DomainReportSubmitted { Status: ReportStatus.Pending } e => new ReportSubmitted(
                EventId: Guid.CreateVersion7(),
                OccurredAt: clock.GetUtcNow(),
                ReportId: e.ReportId.Value,
                ReportedUserId: e.ReportedUserId.Value,
                PostId: e.PostId.Value
            ),
            _ => null,
        };
}
