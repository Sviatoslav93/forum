using Forum.Moderation.Api.Domain.PostSnapshots;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// Judges whether the evidence of a report breaks a forum rule. The prototype's assessor is a local language
/// model; a human moderator or another model could take its place.
/// </summary>
public interface IReportAssessor
{
    /// <summary>
    /// The verdict on the post, against all forum rules; the reporter's reason is context only. A failed
    /// result means no verdict could be made (for example, the model's answer was unusable). An exception
    /// means the assessor could not be reached, which may pass.
    /// </summary>
    Task<Result<Assessment>> AssessAsync(PostSnapshot evidence, Reason reason, CancellationToken cancellationToken);
}
