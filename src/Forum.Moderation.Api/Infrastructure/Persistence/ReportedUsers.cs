using Forum.BuildingBlocks.Domain;
using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.Reports;
using Microsoft.EntityFrameworkCore;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

// Saving runs the OutboxInterceptor, which writes the aggregate's events to the outbox in the same transaction as
// the reports.
internal sealed class ReportedUsers(ModerationDbContext db) : IReportedUsers
{
    public IUnitOfWork UnitOfWork => db;

    public Task<ReportedUser?> FindAsync(UserId userId, CancellationToken cancellationToken) =>
        db.ReportedUsers.Include(u => u.Reports).SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public void Store(ReportedUser reportedUser)
    {
        var entry = db.Entry(reportedUser);
        if (entry.State == EntityState.Detached)
        {
            // The first report about this user. Two first reports at once both insert the same key; the
            // second fails on it and retries as an update.
            db.ReportedUsers.Add(reportedUser);
        }
        else
        {
            // A new report adds a row to reports but leaves reported_users as it is. Bumping the version
            // updates it, with the old version in the WHERE clause, so a concurrent save is detected.
            entry.Property<int>(ReportedUserConfiguration.Version).CurrentValue++;
        }
    }
}
