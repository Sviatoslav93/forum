using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Features.GetMyStanding;
using Forum.Moderation.Api.Features.GetReportedUser;
using Forum.Moderation.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Forum.Moderation.Api.Features;

/// <summary>The post a report cites, as the account page shows it: its ID and the start of its text.</summary>
/// <param name="Excerpt">Up to <see cref="ExcerptLength"/> characters, then "…". Null if Moderation has no copy of
/// the post.</param>
public sealed record PostView(Guid Id, string? Excerpt)
{
    public const int ExcerptLength = 280;

    public static string Shorten(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Length <= ExcerptLength)
        {
            return content;
        }

        // Don't cut an emoji (or any surrogate pair) in half.
        var length = char.IsHighSurrogate(content[ExcerptLength - 1]) ? ExcerptLength - 1 : ExcerptLength;
        return string.Concat(content.AsSpan(0, length), "…");
    }

    internal static PostView From(PostId postId, IReadOnlyDictionary<PostId, PostSnapshot> snapshots) =>
        new(postId.Value, snapshots.TryGetValue(postId, out var snapshot) ? Shorten(snapshot.Content) : null);
}

// Shared by the account page's reads.
internal static class ReportViews
{
    /// <summary>Moderation's copies of the given posts, by ID.</summary>
    public static async Task<Dictionary<PostId, PostSnapshot>> LoadSnapshotsAsync(
        this ModerationDbContext db,
        IEnumerable<PostId> postIds,
        CancellationToken cancellationToken
    )
    {
        var ids = postIds.Distinct().ToList();
        return ids.Count == 0
            ? []
            : await db
                .PostSnapshots.AsNoTracking()
                .Where(s => ids.Contains(s.PostId))
                .ToDictionaryAsync(s => s.PostId, cancellationToken);
    }

    // Without the rationale: for the reported user (see VerdictView).
    public static VerdictView? ToVerdictView(this Assessment? assessment) =>
        assessment is { } a ? new VerdictView(a.Violates, a.RuleId, a.RulesVersion, a.AssessedAt) : null;

    public static AssessmentView? ToView(this Assessment? assessment) =>
        assessment is { } a
            ? new AssessmentView(a.Violates, a.RuleId, a.Rationale, a.RulesVersion, a.AssessedAt)
            : null;
}
