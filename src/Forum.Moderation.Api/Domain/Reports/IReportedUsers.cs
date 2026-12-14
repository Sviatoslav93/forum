using Forum.BuildingBlocks.Domain;

namespace Forum.Moderation.Api.Domain.Reports;

public interface IReportedUsers : IRepository<ReportedUser>
{
    /// <summary>The reported user with all their reports, or null if nobody has reported them yet.</summary>
    Task<ReportedUser?> FindAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>
    /// Stages the reported user, new or loaded, so that saving detects a concurrent save of the same user: save
    /// with <see cref="IUnitOfWork.TrySaveChangesAsync"/>, which returns false if another report about the same
    /// user was saved since it was loaded. The caller then loads it again and retries.
    /// </summary>
    void Store(ReportedUser reportedUser);
}
