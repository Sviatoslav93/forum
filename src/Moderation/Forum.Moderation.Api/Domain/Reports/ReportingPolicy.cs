using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// The rules for when reports lead to a block: the number of distinct reporters with valid reports that
/// reaches the blocking threshold. Configured as Moderation:BlockThreshold, default 5.
/// </summary>
public sealed record ReportingPolicy
{
    private ReportingPolicy(int blockThreshold) => BlockThreshold = blockThreshold;

    public int BlockThreshold { get; }

    public static Result<ReportingPolicy> Create(int blockThreshold) =>
        blockThreshold >= 1
            ? new ReportingPolicy(blockThreshold)
            : new ValidationError("The blocking threshold must be at least 1.");
}
