namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// Where a report is in its life. Only <see cref="Valid"/> reports count toward the blocking threshold.
/// Without AI assessment every report is valid as soon as it is filed; <see cref="Pending"/> and
/// <see cref="Rejected"/> are kept for the assessment step of the target design.
/// </summary>
public enum ReportStatus
{
    Pending,
    Valid,
    Rejected,
}
