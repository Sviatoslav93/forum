using Forum.BuildingBlocks.Application;
using Forum.Contracts.Discussions;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using FunctionalPrimitives;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.Features.OnPostCreated;

/// <summary>
/// Discussions published a post: keep a snapshot of it, so a report citing it can be checked against its
/// author, and keeps its evidence if the post goes away. Adding a snapshot twice keeps the first.
/// </summary>
public sealed class PostCreatedConsumer(IPostSnapshots postSnapshots) : IIntegrationEventConsumer<PostCreated>
{
    public async Task<Result<Unit>> HandleAsync(PostCreated integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        await postSnapshots.AddAsync(
            new PostSnapshot(
                PostId.From(integrationEvent.PostId),
                UserId.From(integrationEvent.AuthorId),
                integrationEvent.Content,
                integrationEvent.CreatedAt,
                integrationEvent.AuthorName
            ),
            cancellationToken
        );
        return Unit.Value;
    }
}
