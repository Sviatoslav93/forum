using System.Collections.Concurrent;
using System.Diagnostics;

namespace Forum.BuildingBlocks.Messaging.IntegrationTests.Fixtures;

/// <summary>
/// Records the spans the messaging code, Npgsql and the RabbitMQ client finish, as an OpenTelemetry exporter
/// would see them. Listeners are process-wide, so tests pick their own spans out by database or service.
/// </summary>
public sealed class ActivityRecorder : IDisposable
{
    private static readonly HashSet<string> Sources =
    [
        MessagingTelemetry.ActivitySourceName,
        "Npgsql",
        "RabbitMQ.Client.Publisher",
        "RabbitMQ.Client.Subscriber",
    ];

    private readonly ConcurrentQueue<Activity> _stopped = new();
    private readonly ActivityListener _listener;

    public ActivityRecorder()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => Sources.Contains(source.Name),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _stopped.Enqueue,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public IReadOnlyList<Activity> Messaging =>
        [.. _stopped.Where(a => a.Source.Name == MessagingTelemetry.ActivitySourceName)];

    /// <summary>The SQL commands run against <paramref name="database"/>.</summary>
    public IReadOnlyList<Activity> Sql(string database) =>
        [.. _stopped.Where(a => a.Source.Name == "Npgsql" && a.TagObjects.Any(t => Equals(t.Value, database)))];

    public void Dispose() => _listener.Dispose();
}
