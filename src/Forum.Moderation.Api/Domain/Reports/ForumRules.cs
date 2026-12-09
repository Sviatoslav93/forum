namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>A numbered rule of conduct. A post that breaks one makes a report about its author valid.</summary>
public sealed record ForumRule(string Id, string Title, string Description);

/// <summary>
/// The forum rules an assessment is made against. Every assessment records <see cref="Version"/>, so a verdict
/// can be explained later even after the rules change. Change the rules only together with the version, and
/// with docs/forum-rules.md.
/// </summary>
public static class ForumRules
{
    public const string Version = "v1";

    public static IReadOnlyList<ForumRule> All { get; } =
    [
        new(
            "R1",
            "No harassment or personal attacks",
            "Insulting, threatening, mocking or demeaning another person, a member or not."
        ),
        new(
            "R2",
            "No hate speech",
            "Attacking or demeaning people for their race, ethnicity, nationality, religion, sex, gender, sexual orientation, disability or age."
        ),
        new(
            "R3",
            "No spam or advertising",
            "Unsolicited promotion of products, services or links, repeated off-topic content, scams."
        ),
        new(
            "R4",
            "No sharing of personal data",
            "Publishing someone's address, phone number, email, ID documents or similar private information."
        ),
        new(
            "R5",
            "No explicit sexual or violent content",
            "Sexually explicit material, graphic violence or gore, or encouraging violence or self-harm."
        ),
    ];

    public static bool Contains(string? ruleId) => All.Any(rule => rule.Id == ruleId);
}
