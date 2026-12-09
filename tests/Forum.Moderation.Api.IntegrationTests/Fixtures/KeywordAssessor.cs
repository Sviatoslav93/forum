using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.IntegrationTests.Fixtures;

/// <summary>Stands in for the language model: a post with "idiot" in it breaks R1, any other post is fine.</summary>
public sealed class KeywordAssessor : IReportAssessor
{
    private int _calls;

    public int Calls => _calls;

    public Task<Result<Assessment>> AssessAsync(
        PostSnapshot evidence,
        Reason reason,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(evidence);
        Interlocked.Increment(ref _calls);
        var violates = evidence.Content.Contains("idiot", StringComparison.OrdinalIgnoreCase);
        return Task.FromResult(
            Assessment.Create(
                violates,
                violates ? "R1" : null,
                violates ? "Insults other members." : "A harmless post.",
                DateTimeOffset.UtcNow
            )
        );
    }
}
