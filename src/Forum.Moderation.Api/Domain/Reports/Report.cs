using Forum.BuildingBlocks.Domain;

namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// One reporter's complaint about one reported user. It cites one of their posts as evidence and gives a
/// reason. Part of the <see cref="ReportedUser"/> aggregate: it is only created and changed through it.
/// </summary>
public sealed class Report : Entity<ReportId>
{
    internal Report(
        ReportId id,
        UserId reporterId,
        PostId postId,
        Reason reason,
        ReportStatus status,
        DateTimeOffset submittedAt
    )
        : base(id)
    {
        ReporterId = reporterId;
        PostId = postId;
        Reason = reason;
        Status = status;
        SubmittedAt = submittedAt;
    }

    /// <summary>For EF Core materialization only.</summary>
    private Report() { }

    public UserId ReporterId { get; private set; }

    /// <summary>The evidence: a post written by the reported user.</summary>
    public PostId PostId { get; private set; }

    public Reason Reason { get; private set; } = null!;

    public ReportStatus Status { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>The verdict that made the report valid or rejected; null while pending or without assessment.</summary>
    public Assessment? Assessment { get; private set; }

    /// <summary>Applies the verdict to a pending report. Returns false, changing nothing, if it isn't pending.</summary>
    internal bool Assess(Assessment assessment)
    {
        if (Status != ReportStatus.Pending)
        {
            return false;
        }

        Assessment = assessment;
        Status = assessment.Violates ? ReportStatus.Valid : ReportStatus.Rejected;
        return true;
    }
}
