using Forum.Contracts.Discussions;
using Forum.Contracts.Identity;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Features.OnPostCreated;
using Forum.Moderation.Api.Features.OnUserBlocked;

namespace Forum.Moderation.Api.Tests.Features;

public sealed class ConsumerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PostCreated_KeepsASnapshotOfThePost()
    {
        var snapshots = new FakePostSnapshots();
        var created = new PostCreated(
            Guid.NewGuid(),
            Now,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Buy cheap pills",
            Now,
            "frank@forum.test"
        );

        var result = await new PostCreatedConsumer(snapshots).HandleAsync(created, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var snapshot = snapshots.Snapshots[PostId.From(created.PostId)];
        snapshot.AuthorId.ShouldBe(UserId.From(created.AuthorId));
        snapshot.Content.ShouldBe("Buy cheap pills");
        snapshot.CreatedAt.ShouldBe(Now);
        snapshot.AuthorName.ShouldBe("frank@forum.test");
    }

    [Fact]
    public async Task PostCreated_WithoutAuthorName_KeepsASnapshotWithoutIt()
    {
        // Events published before PostCreated carried the author's name.
        var snapshots = new FakePostSnapshots();
        var created = new PostCreated(Guid.NewGuid(), Now, Guid.NewGuid(), Guid.NewGuid(), "Hi", Now);

        await new PostCreatedConsumer(snapshots).HandleAsync(created, CancellationToken.None);

        snapshots.Snapshots[PostId.From(created.PostId)].AuthorName.ShouldBeNull();
    }

    [Fact]
    public async Task UserBlocked_StopsTheUserFromReporting()
    {
        var blockedUsers = new FakeBlockedUsers();
        var blocked = new UserBlocked(Guid.NewGuid(), Now, Guid.NewGuid());

        var result = await new UserBlockedConsumer(blockedUsers).HandleAsync(blocked, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        blockedUsers.Blocked.ShouldContain(UserId.From(blocked.UserId));
    }
}
