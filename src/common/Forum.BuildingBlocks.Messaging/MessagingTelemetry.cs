using System.Diagnostics;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Forum.BuildingBlocks.Messaging;

/// <summary>
/// Tracing for the work the messaging building block does outside an HTTP request. Such work has no request
/// span to hang its SQL on, so each command would be a trace of its own. Instead the relay opens a span for a
/// batch it publishes and the consumer host one for each message it handles, and the relay's idle polls, one a
/// second, are not traced at all.
/// </summary>
public static class MessagingTelemetry
{
    /// <summary>The ActivitySource of these spans; the OpenTelemetry setup must listen to it.</summary>
    public const string ActivitySourceName = "Forum.Messaging";

    /// <summary>The span the relay opens around a batch it publishes.</summary>
    public const string OutboxPublish = "outbox publish";

    internal static readonly ActivitySource Source = new(ActivitySourceName);

    private static readonly AsyncLocal<bool> SqlUntraced = new();

    /// <summary>
    /// Leaves out of the traces the SQL the relay runs to look for work, so an idle poll leaves no trace.
    /// Call it on the Npgsql options of every DbContext the messaging building block uses.
    /// </summary>
    public static NpgsqlDbContextOptionsBuilder ExcludeRelayPollsFromTraces(this NpgsqlDbContextOptionsBuilder npgsql)
    {
        ArgumentNullException.ThrowIfNull(npgsql);
        return npgsql.ConfigureDataSource(dataSource =>
            dataSource.ConfigureTracing(tracing =>
                tracing.ConfigureCommandFilter(_ => !SqlUntraced.Value).ConfigureBatchFilter(_ => !SqlUntraced.Value)
            )
        );
    }

    /// <summary>
    /// Until disposed, the SQL this async flow runs is not traced (with <see cref="ExcludeRelayPollsFromTraces"/>).
    /// Disposing it again does nothing more.
    /// </summary>
    internal static UntracedSql SuppressSqlTracing()
    {
        var scope = new UntracedSql(SqlUntraced.Value);
        SqlUntraced.Value = true;
        return scope;
    }

    internal readonly struct UntracedSql(bool previous) : IDisposable
    {
        public void Dispose() => SqlUntraced.Value = previous;
    }
}
