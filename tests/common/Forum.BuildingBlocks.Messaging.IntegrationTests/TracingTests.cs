using System.Diagnostics;
using Forum.BuildingBlocks.Messaging.IntegrationTests.Fixtures;

namespace Forum.BuildingBlocks.Messaging.IntegrationTests;

// What the traces show: the relay's idle polls show nothing, a batch it publishes is one trace with its SQL
// inside, and a consumed message is one span with the consumer's SQL inside.
[Collection(BrokerCollection.Name)]
public sealed class TracingTests(BrokerFixture broker) : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private TestMessaging _messaging = null!;

    public async Task InitializeAsync() => _messaging = await TestMessaging.CreateAsync(broker);

    public async Task DisposeAsync() => await _messaging.DisposeAsync();

    [Fact]
    public async Task PublishPending_EmptyOutbox_TracesNothing()
    {
        using var recorder = new ActivityRecorder();

        await _messaging.Relay.PublishPendingAsync(CancellationToken.None);

        recorder.Sql(_messaging.Database).ShouldBeEmpty();
        recorder.Messaging.ShouldBeEmpty();
    }

    [Fact]
    public async Task PublishPending_WithMessages_TracesTheBatchAsOneSpanWithItsSql()
    {
        await _messaging.DeclareQueueAsync(nameof(TestEvent));
        await _messaging.AddToOutboxAsync(
            new TestEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow, "one"),
            new TestEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow, "two")
        );
        using var recorder = new ActivityRecorder();

        await _messaging.Relay.PublishPendingAsync(CancellationToken.None);

        var publish = recorder.Messaging.ShouldHaveSingleItem();
        publish.OperationName.ShouldBe(MessagingTelemetry.OutboxPublish);
        publish.Parent.ShouldBeNull();
        publish.GetTagItem("messaging.batch.message_count").ShouldBe(2);
        var sql = recorder.Sql(_messaging.Database);
        sql.ShouldNotBeEmpty();
        sql.ShouldAllBe(a => a.TraceId == publish.TraceId);
    }

    [Fact]
    public async Task ConsumedMessage_IsOneSpanWithTheConsumerSql_InThePublishersTrace()
    {
        using var recorder = new ActivityRecorder();
        await _messaging.Host.StartAsync();
        await _messaging.WaitForQueueAsync(Timeout);
        var sent = new TestEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow, "traced");

        await _messaging.AddToOutboxAsync(sent);
        await WaitUntilAsync(() => ProcessSpan(recorder, sent.EventId) is not null);
        await _messaging.Host.StopAsync();

        var process = ProcessSpan(recorder, sent.EventId).ShouldNotBeNull();
        process.OperationName.ShouldBe($"{nameof(TestEvent)} process");
        process.Status.ShouldBe(ActivityStatusCode.Ok);
        var publish = recorder.Messaging.Single(a => a.OperationName == MessagingTelemetry.OutboxPublish);
        process.TraceId.ShouldBe(publish.TraceId);
        recorder
            .Sql(_messaging.Database)
            .ShouldContain(a => a.ParentSpanId == process.SpanId, "the inbox insert runs inside the span");
    }

    [Fact]
    public async Task RejectedMessage_ProcessSpanIsAnError()
    {
        using var recorder = new ActivityRecorder();
        await _messaging.Host.StartAsync();
        await _messaging.WaitForQueueAsync(Timeout);
        var sent = new FailingEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow);

        await _messaging.AddToOutboxAsync(sent);
        await WaitUntilAsync(() => ProcessSpan(recorder, sent.EventId) is not null);
        await _messaging.Host.StopAsync();

        ProcessSpan(recorder, sent.EventId).ShouldNotBeNull().Status.ShouldBe(ActivityStatusCode.Error);
    }

    private static Activity? ProcessSpan(ActivityRecorder recorder, Guid eventId) =>
        recorder.Messaging.SingleOrDefault(a =>
            a.Kind == ActivityKind.Consumer && Equals(a.GetTagItem("messaging.message.id"), eventId.ToString())
        );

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
