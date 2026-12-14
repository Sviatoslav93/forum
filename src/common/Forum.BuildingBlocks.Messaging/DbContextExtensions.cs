using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Forum.BuildingBlocks.Messaging;

public static class DbContextExtensions
{
    /// <summary>
    /// Saves the tracked changes, or returns false if a concurrent save got there first: a stale concurrency token
    /// or a duplicate key. The tracked changes, outbox messages included, are then forgotten; the caller reloads.
    /// Inside an open transaction EF Core rolls back to a savepoint, so the transaction stays usable.
    /// </summary>
    public static async Task<bool> TrySaveChangesAsync(this DbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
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
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
