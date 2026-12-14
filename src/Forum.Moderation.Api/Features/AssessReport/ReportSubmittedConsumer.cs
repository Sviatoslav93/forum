using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using FunctionalPrimitives;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;
using ReportSubmitted = Forum.Contracts.Moderation.ReportSubmitted;

namespace Forum.Moderation.Api.Features.AssessReport;

/// <summary>
/// A pending report was submitted: ask the assessor whether the cited post breaks a forum rule, and record the
/// verdict, which makes the report valid or rejected. A valid report may reach the blocking threshold.
/// </summary>
/// <remarks>
/// An assessor that can't be reached throws: the consumer host tries again, then dead-letters the message, and
/// the report stays pending. An unusable verdict is a failed result and is dead-lettered at once: asking the
/// same model the same question again would give the same answer. Either way nobody is blocked on a guess. A
/// verdict that keeps losing concurrent saves is a conflict, which the consumer host also tries again.
/// </remarks>
public sealed class ReportSubmittedConsumer(
    IReportedUsers reportedUsers,
    IPostSnapshots postSnapshots,
    IReportAssessor assessor,
    ReportingPolicy policy
) : IIntegrationEventConsumer<ReportSubmitted>
{
    /// <summary>As in SubmitReportHandler: other reports about the same user may be saved at the same time.</summary>
    public const int MaxAttempts = 10;

    public async Task<Result<Unit>> HandleAsync(ReportSubmitted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        var reportId = ReportId.From(integrationEvent.ReportId);
        var reportedUser = await reportedUsers.FindAsync(
            UserId.From(integrationEvent.ReportedUserId),
            cancellationToken
        );
        var report = reportedUser?.Reports.FirstOrDefault(r => r.Id == reportId);
        if (reportedUser is null || report is null)
        {
            return new NotFoundError("Report not found.");
        }

        // Assessed already (a redelivered event): don't ask the model again.
        if (report.Status != ReportStatus.Pending)
        {
            return Unit.Value;
        }

        var evidence = await postSnapshots.FindAsync(report.PostId, cancellationToken);
        if (evidence is null)
        {
            return new NotFoundError("The cited post is unknown.");
        }

        var assessment = await assessor.AssessAsync(evidence, report.Reason, cancellationToken);
        if (assessment.IsFailure)
        {
            return Result.Failure<Unit>([.. assessment.Errors]);
        }

        // The model is slow: other reports about the same user may have been saved meanwhile. If so, reload and
        // apply the same verdict again, without asking the model a second time.
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var recorded = reportedUser.RecordAssessment(reportId, assessment.Value, policy);
            if (recorded.IsFailure)
            {
                return recorded;
            }

            reportedUsers.Store(reportedUser);
            if (await reportedUsers.UnitOfWork.TrySaveChangesAsync(cancellationToken))
            {
                return recorded;
            }

            reportedUser = await reportedUsers.FindAsync(reportedUser.Id, cancellationToken);
            if (reportedUser is null)
            {
                return new NotFoundError("Report not found.");
            }
        }

        return new ConflictError("Too many reports about this user at once; the assessment will be retried.");
    }
}
