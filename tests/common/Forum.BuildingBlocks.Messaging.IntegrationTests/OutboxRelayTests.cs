using System.Text;
using System.Text.Json;
using Forum.BuildingBlocks.Messaging.IntegrationTests.Fixtures;

namespace Forum.BuildingBlocks.Messaging.IntegrationTests;

[Collection(BrokerCollection.Name)]
public sealed class OutboxRelayTests(BrokerFixture broker) : IAsyncLifetime
{
    private TestMessaging _messaging = null!;

    public async Task InitializeAsync() => _messaging = await TestMessaging.CreateAsync(broker);

    public async Task DisposeAsync() => await _messaging.DisposeAsync();

    [Fact]
    public async Task PublishPending_BoundEvent_PublishesItAndMarksItProcessed()
    {
        await _messaging.DeclareQueueAsync(nameof(TestEvent));
        var sent = new TestEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow, "hello");
        await _messaging.AddToOutboxAsync(sent);

        var published = await _messaging.Relay.PublishPendingAsync(CancellationToken.None);

        published.ShouldBe(1);
        var message = (await _messaging.GetAsync(_messaging.Service, TimeSpan.FromSeconds(5))).ShouldNotBeNull();
        message.BasicProperties.MessageId.ShouldBe(sent.EventId.ToString());
        message.BasicProperties.Type.ShouldBe(nameof(TestEvent));
        JsonSerializer
            .Deserialize<TestEvent>(Encoding.UTF8.GetString(message.Body.Span), JsonSerializerOptions.Web)
            .ShouldBe(sent);
        (await _messaging.OutboxAsync()).ShouldHaveSingleItem().ProcessedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task PublishPending_NoQueueIsBound_KeepsTheMessageForLater()
    {
        await _messaging.AddToOutboxAsync(new UnroutedEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow));

        var published = await _messaging.Relay.PublishPendingAsync(CancellationToken.None);

        published.ShouldBe(0);
        (await _messaging.OutboxAsync()).ShouldHaveSingleItem().ProcessedAt.ShouldBeNull();
    }

    [Fact]
    public async Task PublishPending_AlreadyProcessed_IsNotPublishedAgain()
    {
        await _messaging.DeclareQueueAsync(nameof(TestEvent));
        await _messaging.AddToOutboxAsync(new TestEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow, "once"));

        await _messaging.Relay.PublishPendingAsync(CancellationToken.None);
        var second = await _messaging.Relay.PublishPendingAsync(CancellationToken.None);

        second.ShouldBe(0);
        (await _messaging.GetAsync(_messaging.Service, TimeSpan.FromSeconds(2))).ShouldNotBeNull();
        (await _messaging.GetAsync(_messaging.Service, TimeSpan.FromSeconds(1))).ShouldBeNull();
    }
}
