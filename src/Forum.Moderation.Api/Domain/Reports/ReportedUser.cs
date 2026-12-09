using Forum.BuildingBlocks.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// A user other users have reported, with all the reports about them. Reports are about users, not posts.
/// The aggregate guards the two rules of the task: a reporter counts once per reported user, whatever post
/// they cite; and reaching the blocking threshold happens exactly once.
/// </summary>
public sealed class ReportedUser : AggregateRoot<UserId>
{
    private readonly List<Report> _reports = [];

    private ReportedUser(UserId id)
        : base(id) { }

    /// <summary>For EF Core materialization only.</summary>
    private ReportedUser() { }

    public IReadOnlyList<Report> Reports => _reports;

    /// <summary>When the valid reporter count first met the threshold; null until then. Never reset.</summary>
    public DateTimeOffset? ThresholdReachedAt { get; private set; }

    /// <summary>
    /// The distinct reporters whose report counts. A reporter has at most one report here, so that is the
    /// number of valid reports.
    /// </summary>
    public int ValidReporterCount => _reports.Count(report => report.Status == ReportStatus.Valid);

    /// <summary>A user nobody has reported yet.</summary>
    public static ReportedUser Start(UserId userId) => new(userId);

    public Result<ReportId> FileReport(
        UserId reporterId,
        PostSnapshot evidence,
        Reason reason,
        ReportingPolicy policy,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(reason);
        ArgumentNullException.ThrowIfNull(policy);

        if (evidence.AuthorId != Id)
        {
            return new ValidationError("The cited post must be written by the reported user.");
        }

        if (reporterId == Id)
        {
            return new ValidationError("Users cannot report themselves.");
        }

        // A second report from the same reporter is a duplicate whatever post it cites, and is not stored.
        if (_reports.Any(report => report.ReporterId == reporterId))
        {
            return new ConflictError("You have already reported this user.");
        }

        // Report times have microsecond precision, as stored: the report, its events and what is read back agree.
        var filedAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
        var report = new Report(ReportId.New(), reporterId, evidence.PostId, reason, filedAt);
        _reports.Add(report);
        Raise(new ReportFiled(report.Id, reporterId, Id, evidence.PostId));

        if (ThresholdReachedAt is null && ValidReporterCount >= policy.BlockThreshold)
        {
            ThresholdReachedAt = filedAt;
            Raise(new ThresholdReached(Id, ValidReporterCount, policy.BlockThreshold, filedAt));
        }

        return report.Id;
    }
}
