using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.Reports;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

// SaveChanges runs the OutboxInterceptor, which writes the aggregate's events to the outbox in the same
// transaction as the reports.
internal sealed class ReportedUsers(ModerationDbContext db) : IReportedUsers
{
    public Task<ReportedUser?> FindAsync(UserId userId, CancellationToken cancellationToken) =>
        db.ReportedUsers.Include(u => u.Reports).SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public async Task<bool> TrySaveAsync(ReportedUser reportedUser, CancellationToken cancellationToken)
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

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception is DbUpdateConcurrencyException
                || exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
            )
        {
            // Forget this attempt (the aggregate, its new report, its outbox messages): the caller reloads.
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
