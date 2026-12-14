using Forum.BuildingBlocks.Domain;
using Forum.BuildingBlocks.Messaging;
using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Discussions.Api.Domain.Posts;
using Microsoft.EntityFrameworkCore;

namespace Forum.Discussions.Api.Infrastructure.Persistence;

// Posts, the local copy of blocked authors, and the outbox and inbox of integration events.
// Tables and columns are snake_case: the post list is read with plain SQL. It is the unit of work of the posts
// repository.
public sealed class DiscussionsDbContext(DbContextOptions<DiscussionsDbContext> options)
    : DbContext(options),
        IUnitOfWork
{
    public DbSet<Post> Posts => Set<Post>();

    public DbSet<BlockedAuthor> BlockedAuthors => Set<BlockedAuthor>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default) =>
        DbContextExtensions.TrySaveChangesAsync(this, cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DiscussionsDbContext).Assembly).ApplyMessaging();
}
