using Forum.BuildingBlocks.Domain;
using Forum.Contracts;

namespace Forum.Discussions.Api.Infrastructure.Outbox;

/// <summary>
/// Which domain events leave Discussions, and in what shape. Domain events not listed stay inside the
/// context. The published shape is a contract: change it only in ways consumers can still read.
/// </summary>
/// <remarks>
/// The domain event and the contract are both called <c>PostCreated</c>, so they are written out in full.
/// </remarks>
internal static class IntegrationEvents
{
    public static IIntegrationEvent? From(IDomainEvent domainEvent) =>
        domainEvent switch
        {
            Domain.Posts.PostCreated e => new Contracts.Discussions.PostCreated(
                EventId: Guid.CreateVersion7(),
                // Every event carries when it happened; for this one that is the post's creation time.
                OccurredAt: e.CreatedAt,
                PostId: e.PostId.Value,
                AuthorId: e.AuthorId.Value,
                Content: e.Content.Value,
                CreatedAt: e.CreatedAt
            ),
            _ => null,
        };
}
