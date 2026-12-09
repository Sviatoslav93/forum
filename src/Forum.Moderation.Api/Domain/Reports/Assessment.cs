using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// The verdict on one report: whether the cited post breaks a forum rule, which one, and why. A violation
/// makes the report valid; no violation rejects it. Made against <see cref="ForumRules.Version"/>.
/// </summary>
public sealed record Assessment
{
    public const int MaxRationaleLength = 500;

    private Assessment(bool violates, string? ruleId, string rationale, string rulesVersion, DateTimeOffset assessedAt)
    {
        Violates = violates;
        RuleId = ruleId;
        Rationale = rationale;
        RulesVersion = rulesVersion;
        AssessedAt = assessedAt;
    }

    public bool Violates { get; }

    /// <summary>The rule the post breaks; null when it breaks none.</summary>
    public string? RuleId { get; }

    /// <summary>A short explanation of the verdict, for support and audit.</summary>
    public string Rationale { get; }

    public string RulesVersion { get; }

    public DateTimeOffset AssessedAt { get; }

    public static Result<Assessment> Create(bool violates, string? ruleId, string? rationale, DateTimeOffset assessedAt)
    {
        List<Error> errors = [];

        if (violates && !ForumRules.Contains(ruleId))
        {
            errors.Add(new ValidationError("A violation must name one of the forum rules."));
        }

        if (string.IsNullOrWhiteSpace(rationale) || rationale.Length > MaxRationaleLength)
        {
            errors.Add(new ValidationError($"The rationale must be 1-{MaxRationaleLength} characters."));
        }

        if (errors.Count > 0)
        {
            return Result.Failure<Assessment>([.. errors]);
        }

        // Microsecond precision, as stored, like the report's own time.
        var at = assessedAt.AddTicks(-(assessedAt.Ticks % TimeSpan.TicksPerMicrosecond));
        return new Assessment(violates, violates ? ruleId : null, rationale!, ForumRules.Version, at);
    }
}
