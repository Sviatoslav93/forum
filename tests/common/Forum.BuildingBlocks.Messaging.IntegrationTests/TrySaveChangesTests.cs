using Forum.BuildingBlocks.Messaging.Inbox;
using Forum.BuildingBlocks.Messaging.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Forum.BuildingBlocks.Messaging.IntegrationTests;

[Collection(BrokerCollection.Name)]
public sealed class TrySaveChangesTests(BrokerFixture broker) : IAsyncLifetime
{
    private TestMessaging _messaging = null!;

    public async Task InitializeAsync() => _messaging = await TestMessaging.CreateAsync(broker);

    public async Task DisposeAsync() => await _messaging.DisposeAsync();

    [Fact]
    public async Task TrySaveChanges_NoConflict_SavesAndReturnsTrue()
    {
        await using var scope = _messaging.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        db.Add(NewRow(Guid.CreateVersion7()));

        (await db.TrySaveChangesAsync(CancellationToken.None)).ShouldBeTrue();
        (await _messaging.InboxCountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task TrySaveChanges_DuplicateKey_ReturnsFalseAndForgetsTheChanges()
    {
        var messageId = Guid.CreateVersion7();
        await SaveRowAsync(messageId);
        await using var scope = _messaging.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        db.Add(NewRow(messageId));

        (await db.TrySaveChangesAsync(CancellationToken.None)).ShouldBeFalse();
        db.ChangeTracker.Entries().ShouldBeEmpty();
    }

    [Fact]
    public async Task TrySaveChanges_LosesInsideATransaction_TheTransactionCanStillSaveAndCommit()
    {
        // As a consumer's retry loop does inside the dispatcher's inbox transaction.
        var taken = Guid.CreateVersion7();
        await SaveRowAsync(taken);
        await using var scope = _messaging.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        await db
            .Database.CreateExecutionStrategy()
            .ExecuteAsync(async () =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync();

                db.Add(NewRow(taken));
                (await db.TrySaveChangesAsync(CancellationToken.None)).ShouldBeFalse();

                db.Add(NewRow(Guid.CreateVersion7()));
                (await db.TrySaveChangesAsync(CancellationToken.None)).ShouldBeTrue();

                await transaction.CommitAsync();
            });

        (await _messaging.InboxCountAsync()).ShouldBe(2);
    }

    private async Task SaveRowAsync(Guid messageId)
    {
        await using var scope = _messaging.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        db.Add(NewRow(messageId));
        await db.SaveChangesAsync();
    }

    private static InboxMessage NewRow(Guid messageId) =>
        new()
        {
            MessageId = messageId,
            Consumer = "test",
            ProcessedAt = DateTimeOffset.UtcNow,
        };
}
