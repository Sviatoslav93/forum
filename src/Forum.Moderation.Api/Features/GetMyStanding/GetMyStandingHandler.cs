using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Infrastructure.Persistence;
using FunctionalPrimitives.Monads.Results;
using Microsoft.EntityFrameworkCore;

namespace Forum.Moderation.Api.Features.GetMyStanding;

// A read: no aggregate is changed. A user nobody has reported gets an empty standing, not a 404: for them,
// "no reports" is the normal answer.
public sealed class GetMyStandingHandler(ModerationDbContext db, ReportingPolicy policy)
    : IQueryHandler<GetMyStandingQuery, MyStandingView>
{
    public async Task<Result<MyStandingView>> HandleAsync(GetMyStandingQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var userId = UserId.From(query.UserId);
        var reportedUser = await db
            .ReportedUsers.AsNoTracking()
            .Include(u => u.Reports)
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        var blockedAt = await db
            .BlockedUsers.AsNoTracking()
            .Where(b => b.UserId == query.UserId)
            .Select(b => (DateTimeOffset?)b.BlockedAt)
            .SingleOrDefaultAsync(cancellationToken);

        IReadOnlyList<Report> reports = reportedUser?.Reports ?? [];
        var snapshots = await db.LoadSnapshotsAsync(reports.Select(r => r.PostId), cancellationToken);

        return new MyStandingView(
            blockedAt is not null,
            blockedAt,
            reportedUser?.ValidReporterCount ?? 0,
            reports.Count(r => r.Status == ReportStatus.Pending),
            policy.BlockThreshold,
            reportedUser?.ThresholdReachedAt,
            [
                .. reports
                    .OrderByDescending(r => r.SubmittedAt)
                    .Select(r => new ReportAboutMeView(
                        r.Id.Value,
                        r.Reason.Category.ToString(),
                        r.Status.ToString(),
                        r.SubmittedAt,
                        PostView.From(r.PostId, snapshots),
                        r.Assessment.ToVerdictView()
                    )),
            ]
        );
    }
}
