using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Infrastructure.Persistence;
using FunctionalPrimitives.Monads.Results;
using Microsoft.EntityFrameworkCore;

namespace Forum.Moderation.Api.Features.ListMySubmittedReports;

// A read across ReportedUser aggregates: the reports table filtered by reporter (indexed), with the reported
// user's ID from its foreign key. Nothing is loaded for change.
public sealed class ListMySubmittedReportsHandler(ModerationDbContext db)
    : IQueryHandler<ListMySubmittedReportsQuery, SubmittedReportsView>
{
    public async Task<Result<SubmittedReportsView>> HandleAsync(
        ListMySubmittedReportsQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(query);

        var reporterId = UserId.From(query.ReporterId);
        var rows = await db.Set<Report>()
            .AsNoTracking()
            .Where(r => r.ReporterId == reporterId)
            .OrderByDescending(r => r.SubmittedAt)
            .Select(r => new
            {
                Report = r,
                ReportedUserId = EF.Property<UserId>(r, ReportConfiguration.ReportedUserId),
            })
            .ToListAsync(cancellationToken);

        var snapshots = await db.LoadSnapshotsAsync(rows.Select(row => row.Report.PostId), cancellationToken);

        return new SubmittedReportsView([
            .. rows.Select(row =>
            {
                var r = row.Report;
                var name = snapshots.TryGetValue(r.PostId, out var snapshot) ? snapshot.AuthorName : null;
                return new SubmittedReportView(
                    r.Id.Value,
                    new ReportedUserRef(row.ReportedUserId.Value, name),
                    r.Reason.Category.ToString(),
                    r.Reason.Text,
                    r.Status.ToString(),
                    r.SubmittedAt,
                    PostView.From(r.PostId, snapshots),
                    r.Assessment.ToView()
                );
            }),
        ]);
    }
}
