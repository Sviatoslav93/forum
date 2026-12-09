using Forum.Moderation.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

internal sealed class BlockedUsers(ModerationDbContext db) : IBlockedUsers
{
    public Task<bool> IsBlockedAsync(UserId userId, CancellationToken cancellationToken) =>
        db.BlockedUsers.AnyAsync(b => b.UserId == userId.Value, cancellationToken);

    // ON CONFLICT DO NOTHING keeps the first block time and makes a redelivered UserBlocked a no-op.
    public async Task BlockAsync(UserId userId, DateTimeOffset blockedAt, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO blocked_users (user_id, blocked_at)
            VALUES ({userId.Value}, {blockedAt.ToUniversalTime()})
            ON CONFLICT (user_id) DO NOTHING
            """,
            cancellationToken
        );
}
