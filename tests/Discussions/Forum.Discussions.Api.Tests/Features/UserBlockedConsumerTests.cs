using Forum.Contracts.Identity;
using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Features.OnUserBlocked;

namespace Forum.Discussions.Api.Tests.Features;

public class UserBlockedConsumerTests
{
    private readonly FakeBlockedAuthors _blockedAuthors = new();

    [Fact]
    public async Task Handle_BlocksTheUserAsAnAuthor()
    {
        var userId = Guid.CreateVersion7();
        var consumer = new UserBlockedConsumer(_blockedAuthors);

        var result = await consumer.HandleAsync(
            new UserBlocked(Guid.CreateVersion7(), DateTimeOffset.UtcNow, userId),
            CancellationToken.None
        );

        result.IsSuccess.ShouldBeTrue();
        _blockedAuthors.Blocked.ShouldBe([UserId.From(userId)]);
    }
}
