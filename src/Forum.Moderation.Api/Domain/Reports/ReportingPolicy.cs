using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// The rules for when reports lead to a block: the number of distinct reporters with valid reports that
/// reaches the blocking threshold (Moderation:BlockThreshold, default 5), and whether a report must first be
/// assessed against the forum rules (Moderation:Assessment:Enabled). Without assessment every report is valid
/// as soon as it is submitted.
/// </summary>
public sealed record ReportingPolicy
{
    private ReportingPolicy(int blockThreshold, bool assessReports)
    {
        BlockThreshold = blockThreshold;
        AssessReports = assessReports;
    }

    public int BlockThreshold { get; }

    /// <summary>A new report waits as pending until an assessment makes it valid or rejected.</summary>
    public bool AssessReports { get; }

    public static Result<ReportingPolicy> Create(int blockThreshold, bool assessReports = false) =>
        blockThreshold >= 1
            ? new ReportingPolicy(blockThreshold, assessReports)
            : new ValidationError("The blocking threshold must be at least 1.");
}
