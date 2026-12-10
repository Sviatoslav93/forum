namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>
/// Where a report is in its life. Only <see cref="Valid"/> reports count toward the blocking threshold.
/// Without AI assessment every report is valid as soon as it is submitted. With it, a report is
/// <see cref="Pending"/> until its assessment makes it valid or <see cref="Rejected"/>.
/// </summary>
public enum ReportStatus
{
    Pending,
    Valid,
    Rejected,
}
