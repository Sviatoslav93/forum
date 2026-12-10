using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.Reports;
using Forum.Moderation.Api.Infrastructure.Persistence;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;
using Microsoft.EntityFrameworkCore;

namespace Forum.Moderation.Api.Features.GetReportedUser;

public sealed class GetReportedUserHandler(ModerationDbContext db, ReportingPolicy policy)
    : IQueryHandler<GetReportedUserQuery, ReportedUserView>
{
    public async Task<Result<ReportedUserView>> HandleAsync(
        GetReportedUserQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(query);

        var userId = UserId.From(query.UserId);
        var reportedUser = await db
            .ReportedUsers.AsNoTracking()
            .Include(u => u.Reports)
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (reportedUser is null)
        {
            return new NotFoundError("Nobody has reported this user.");
        }

        return new ReportedUserView(
            reportedUser.Id.Value,
            reportedUser.ValidReporterCount,
            reportedUser.Reports.Count(r => r.Status == ReportStatus.Pending),
            policy.BlockThreshold,
            reportedUser.ThresholdReachedAt,
            [
                .. reportedUser
                    .Reports.OrderBy(r => r.SubmittedAt)
                    .Select(r => new ReportView(
                        r.Id.Value,
                        r.PostId.Value,
                        r.Reason.Category.ToString(),
                        r.Reason.Text,
                        r.Status.ToString(),
                        r.SubmittedAt,
                        r.Assessment is { } a
                            ? new AssessmentView(a.Violates, a.RuleId, a.Rationale, a.RulesVersion, a.AssessedAt)
                            : null
                    )),
            ]
        );
    }
}
