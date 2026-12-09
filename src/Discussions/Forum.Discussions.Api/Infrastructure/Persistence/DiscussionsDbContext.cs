using Forum.Discussions.Api.Domain.Posts;
using Forum.Discussions.Api.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Forum.Discussions.Api.Infrastructure.Persistence;

// Posts, the local copy of blocked authors, and the outbox of integration events waiting to be published.
// Tables and columns are snake_case: the post list is read with plain SQL.
public sealed class DiscussionsDbContext(DbContextOptions<DiscussionsDbContext> options) : DbContext(options)
{
    public DbSet<Post> Posts => Set<Post>();

    public DbSet<BlockedAuthor> BlockedAuthors => Set<BlockedAuthor>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DiscussionsDbContext).Assembly);
}
