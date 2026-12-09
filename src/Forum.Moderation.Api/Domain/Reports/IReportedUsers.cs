namespace Forum.Moderation.Api.Domain.Reports;

public interface IReportedUsers
{
    /// <summary>The reported user with all their reports, or null if nobody has reported them yet.</summary>
    Task<ReportedUser?> FindAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the reported user, and the events it raised to the outbox, in one transaction. Returns false,
    /// and saves nothing, if another report about the same user was saved since it was loaded: the caller
    /// then loads it again and retries.
    /// </summary>
    Task<bool> TrySaveAsync(ReportedUser reportedUser, CancellationToken cancellationToken);
}
