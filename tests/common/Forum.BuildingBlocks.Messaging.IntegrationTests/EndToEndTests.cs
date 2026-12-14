using Forum.BuildingBlocks.Messaging.Consumers;
using Forum.BuildingBlocks.Messaging.IntegrationTests.Fixtures;

namespace Forum.BuildingBlocks.Messaging.IntegrationTests;

// The hosted services running for real: outbox -> relay -> broker -> consumer host -> consumer.
[Collection(BrokerCollection.Name)]
public sealed class EndToEndTests(BrokerFixture broker) : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private TestMessaging _messaging = null!;

    public async Task InitializeAsync()
    {
        _messaging = await TestMessaging.CreateAsync(broker);
        await _messaging.Host.StartAsync();
        await _messaging.WaitForQueueAsync(Timeout);
    }

    public async Task DisposeAsync()
    {
        await _messaging.Host.StopAsync();
        await _messaging.DisposeAsync();
    }

    [Fact]
    public async Task EventInTheOutbox_ReachesItsConsumer()
    {
        var sent = new TestEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow, "end to end");

        await _messaging.AddToOutboxAsync(sent);

        await WaitUntilAsync(() => !_messaging.Received.Items.IsEmpty);
        _messaging.Received.Items.ShouldHaveSingleItem().ShouldBe(sent);
    }

    [Fact]
    public async Task ConsumerReturnsAFailure_MessageGoesToTheDeadLetterQueue()
    {
        var sent = new FailingEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow);

        await _messaging.AddToOutboxAsync(sent);

        var deadLettered = await _messaging.GetAsync(Topology.DeadLetterQueueFor(_messaging.Service), Timeout);
        deadLettered.ShouldNotBeNull().BasicProperties.MessageId.ShouldBe(sent.EventId.ToString());
    }

    [Fact]
    public async Task ConsumerThrowsTwice_IsRetried_AndHandledOnce()
    {
        var sent = new FlakyEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow);

        await _messaging.AddToOutboxAsync(sent);

        await WaitUntilAsync(() => !_messaging.Received.Handled.IsEmpty);
        _messaging.Received.Handled.ShouldHaveSingleItem().ShouldBe(sent.EventId);
        _messaging.Received.Attempts[sent.EventId].ShouldBe(FlakyEventConsumer.FailuresBeforeSuccess + 1);
        (await _messaging.InboxCountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task ConsumerAlwaysThrows_IsRetried_ThenGoesToTheDeadLetterQueue()
    {
        var sent = new ThrowingEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow);

        await _messaging.AddToOutboxAsync(sent);

        var deadLettered = await _messaging.GetAsync(Topology.DeadLetterQueueFor(_messaging.Service), Timeout);
        deadLettered.ShouldNotBeNull().BasicProperties.MessageId.ShouldBe(sent.EventId.ToString());
        _messaging.Received.Attempts[sent.EventId].ShouldBe(RabbitMqConsumerHost<TestDbContext>.MaxAttempts);
        (await _messaging.InboxCountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task ConsumerReturnsAConflictTwice_IsRetried_AndHandledOnce()
    {
        var sent = new ConflictingEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow);

        await _messaging.AddToOutboxAsync(sent);

        await WaitUntilAsync(() => !_messaging.Received.Handled.IsEmpty);
        _messaging.Received.Handled.ShouldHaveSingleItem().ShouldBe(sent.EventId);
        _messaging.Received.Attempts[sent.EventId].ShouldBe(ConflictingEventConsumer.ConflictsBeforeSuccess + 1);
        (await _messaging.InboxCountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task ConsumerAlwaysReturnsAConflict_IsRetried_ThenGoesToTheDeadLetterQueue()
    {
        var sent = new AlwaysConflictingEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow);

        await _messaging.AddToOutboxAsync(sent);

        var deadLettered = await _messaging.GetAsync(Topology.DeadLetterQueueFor(_messaging.Service), Timeout);
        deadLettered.ShouldNotBeNull().BasicProperties.MessageId.ShouldBe(sent.EventId.ToString());
        _messaging.Received.Attempts[sent.EventId].ShouldBe(RabbitMqConsumerHost<TestDbContext>.MaxAttempts);
        (await _messaging.InboxCountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task ConsumerAlwaysReturnsATransientError_IsRetried_ThenGoesToTheDeadLetterQueue()
    {
        var sent = new TransientlyFailingEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow);

        await _messaging.AddToOutboxAsync(sent);

        var deadLettered = await _messaging.GetAsync(Topology.DeadLetterQueueFor(_messaging.Service), Timeout);
        deadLettered.ShouldNotBeNull().BasicProperties.MessageId.ShouldBe(sent.EventId.ToString());
        _messaging.Received.Attempts[sent.EventId].ShouldBe(RabbitMqConsumerHost<TestDbContext>.MaxAttempts);
        (await _messaging.InboxCountAsync()).ShouldBe(0);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTimeOffset.UtcNow + Timeout;
        while (!condition())
        {
            if (DateTimeOffset.UtcNow > deadline)
            {
                throw new TimeoutException("The condition was not met in time.");
            }

            await Task.Delay(100);
        }
    }
}
