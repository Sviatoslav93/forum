using Forum.BuildingBlocks.Domain;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.Tests.Features;

/// <summary>The reported users in memory. It is its own unit of work: saving keeps what was stored.</summary>
internal sealed class FakeReportedUsers : IReportedUsers, IUnitOfWork
{
    private readonly Dictionary<UserId, ReportedUser> _saved = [];
    private readonly List<ReportedUser> _staged = [];

    /// <summary>How many of the next saves lose to a concurrent save.</summary>
    public int ConflictsToSimulate { get; set; }

    /// <summary>Run before each save; a test uses it to submit a competing report first.</summary>
    public Action<FakeReportedUsers>? BeforeSave { get; set; }

    public int SaveAttempts { get; private set; }

    public IReadOnlyDictionary<UserId, ReportedUser> Saved => _saved;

    public IUnitOfWork UnitOfWork => this;

    public Task<ReportedUser?> FindAsync(UserId userId, CancellationToken cancellationToken) =>
        Task.FromResult(_saved.GetValueOrDefault(userId));

    public void Store(ReportedUser reportedUser) => _staged.Add(reportedUser);

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await TrySaveChangesAsync(cancellationToken)
            ? 1
            : throw new InvalidOperationException("A concurrent save won.");

    public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveAttempts++;
        BeforeSave?.Invoke(this);
        if (ConflictsToSimulate > 0)
        {
            ConflictsToSimulate--;
            _staged.Clear();
            return Task.FromResult(false);
        }

        _staged.ForEach(Seed);
        _staged.Clear();
        return Task.FromResult(true);
    }

    /// <summary>Puts a reported user in the store directly, as if saved earlier or by someone else.</summary>
    public void Seed(ReportedUser reportedUser) => _saved[reportedUser.Id] = reportedUser;
}

internal sealed class FakePostSnapshots : IPostSnapshots
{
    public Dictionary<PostId, PostSnapshot> Snapshots { get; } = [];

    public Task<PostSnapshot?> FindAsync(PostId postId, CancellationToken cancellationToken) =>
        Task.FromResult(Snapshots.GetValueOrDefault(postId));

    public Task AddAsync(PostSnapshot snapshot, CancellationToken cancellationToken)
    {
        Snapshots.TryAdd(snapshot.PostId, snapshot);
        return Task.CompletedTask;
    }
}

internal sealed class FakeBlockedUsers : IBlockedUsers
{
    public HashSet<UserId> Blocked { get; } = [];

    public Task<bool> IsBlockedAsync(UserId userId, CancellationToken cancellationToken) =>
        Task.FromResult(Blocked.Contains(userId));

    public Task BlockAsync(UserId userId, DateTimeOffset blockedAt, CancellationToken cancellationToken)
    {
        Blocked.Add(userId);
        return Task.CompletedTask;
    }
}

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

/// <summary>Answers with the verdicts it is given, in order, and records what it was asked.</summary>
internal sealed class FakeReportAssessor : IReportAssessor
{
    public Queue<Result<Assessment>> Verdicts { get; } = new();

    public List<PostSnapshot> Assessed { get; } = [];

    /// <summary>Thrown instead of answering, like an assessor that can't be reached.</summary>
    public Exception? Unreachable { get; set; }

    public Task<Result<Assessment>> AssessAsync(
        PostSnapshot evidence,
        Reason reason,
        CancellationToken cancellationToken
    )
    {
        if (Unreachable is not null)
        {
            throw Unreachable;
        }

        Assessed.Add(evidence);
        return Task.FromResult(Verdicts.Dequeue());
    }
}
