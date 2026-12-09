using Forum.BuildingBlocks.Messaging.IntegrationTests.Fixtures;
using FunctionalPrimitives.Errors;

namespace Forum.BuildingBlocks.Messaging.IntegrationTests;

[Collection(BrokerCollection.Name)]
public sealed class DispatcherTests(BrokerFixture broker) : IAsyncLifetime
{
    private TestMessaging _messaging = null!;

    public async Task InitializeAsync() => _messaging = await TestMessaging.CreateAsync(broker);

    public async Task DisposeAsync() => await _messaging.DisposeAsync();

    [Fact]
    public async Task Dispatch_SameEventTwice_CallsTheConsumerOnce()
    {
        var integrationEvent = new TestEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow, "twice");

        (await _messaging.DispatchAsync(integrationEvent)).IsSuccess.ShouldBeTrue();
        (await _messaging.DispatchAsync(integrationEvent)).IsSuccess.ShouldBeTrue();

        _messaging.Received.Items.ShouldHaveSingleItem().ShouldBe(integrationEvent);
        (await _messaging.InboxCountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Dispatch_ConsumerFails_ReturnsTheErrorAndRecordsNothing()
    {
        var result = await _messaging.DispatchAsync(new FailingEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow));

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
        (await _messaging.InboxCountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Dispatch_EventWithoutConsumer_IsAValidationError()
    {
        var result = await _messaging.DispatchAsync(new UnroutedEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow));

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
    }
}
