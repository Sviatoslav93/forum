using Forum.Discussions.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Forum.Discussions.Api.Infrastructure.Persistence;

internal sealed class BlockedAuthors(DiscussionsDbContext db) : IBlockedAuthors
{
    public Task<bool> IsBlockedAsync(UserId userId, CancellationToken cancellationToken) =>
        db.BlockedAuthors.AnyAsync(b => b.UserId == userId.Value, cancellationToken);

    // ON CONFLICT DO NOTHING keeps the first block time and makes a redelivered (or concurrently
    // delivered) UserBlocked a no-op, without a read-then-write race.
    public async Task BlockAsync(UserId userId, DateTimeOffset blockedAt, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO blocked_authors (user_id, blocked_at)
            VALUES ({userId.Value}, {blockedAt.ToUniversalTime()})
            ON CONFLICT (user_id) DO NOTHING
            """,
            cancellationToken
        );
}
