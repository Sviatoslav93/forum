using Forum.BuildingBlocks.Application;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using FunctionalPrimitives.Errors;
using FunctionalPrimitives.Monads.Results;

namespace Forum.Moderation.Api.Features.SubmitReport;

public sealed class SubmitReportHandler(
    IReportedUsers reportedUsers,
    IPostSnapshots postSnapshots,
    IBlockedUsers blockedUsers,
    ReportingPolicy policy,
    TimeProvider clock
) : ICommandHandler<SubmitReportCommand, ReportId>
{
    /// <summary>
    /// How often to reload and try again when other reports about the same user are saved at once. Each round
    /// of competing saves has a winner, so with n reports racing the last one needs at most n attempts.
    /// </summary>
    public const int MaxAttempts = 10;

    public async Task<Result<ReportId>> HandleAsync(SubmitReportCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // A blocked user's token stays valid until it expires (up to an hour), so the block is enforced
        // here too, from the copy of Identity's blocks that UserBlocked keeps up to date.
        if (await blockedUsers.IsBlockedAsync(command.ReporterId, cancellationToken))
        {
            return new ForbiddenError("Blocked users cannot submit reports.");
        }

        var reason = Reason.Create(command.Category, command.Text);
        if (command.PostId is not { } postId || reason.IsFailure)
        {
            List<Error> errors = command.PostId is null ? [new ValidationError("A post must be cited.")] : [];
            return Result.Failure<ReportId>([.. errors, .. reason.Errors]);
        }

        // The post is known once its PostCreated has arrived. Until then (or for an unknown post) it is 404.
        var evidence = await postSnapshots.FindAsync(PostId.From(postId), cancellationToken);
        if (evidence is null)
        {
            return new NotFoundError("Post not found. A new post can be reported a moment after it is published.");
        }

        // Optimistic concurrency: if another report about the same user is saved between our read and our
        // write, ours is not saved. Reload and decide again: the other report may have been ours (a
        // duplicate), or may have reached the threshold already.
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var reportedUser = await reportedUsers.FindAsync(evidence.AuthorId, cancellationToken)
                ?? ReportedUser.Start(evidence.AuthorId);

            var submitted = reportedUser.SubmitReport(
                command.ReporterId,
                evidence,
                reason.Value,
                policy,
                clock.GetUtcNow()
            );
            if (submitted.IsFailure)
            {
                return submitted;
            }

            reportedUsers.Store(reportedUser);
            if (await reportedUsers.UnitOfWork.TrySaveChangesAsync(cancellationToken))
            {
                return submitted;
            }
        }

        return new ConflictError("Too many reports about this user at once. Please try again.");
    }
}
