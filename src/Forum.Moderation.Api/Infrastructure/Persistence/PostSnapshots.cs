using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Microsoft.EntityFrameworkCore;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

internal sealed class PostSnapshots(ModerationDbContext db) : IPostSnapshots
{
    public Task<PostSnapshot?> FindAsync(PostId postId, CancellationToken cancellationToken) =>
        db.PostSnapshots.AsNoTracking().SingleOrDefaultAsync(s => s.PostId == postId, cancellationToken);

    // ON CONFLICT DO NOTHING: a redelivered PostCreated keeps the first snapshot, without a read-then-write race.
    public async Task AddAsync(PostSnapshot snapshot, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO post_snapshots (post_id, author_id, author_name, content, created_at)
            VALUES ({snapshot.PostId.Value}, {snapshot.AuthorId.Value}, {snapshot.AuthorName}, {snapshot.Content}, {snapshot.CreatedAt.ToUniversalTime()})
            ON CONFLICT (post_id) DO NOTHING
            """,
            cancellationToken
        );
    }
}
