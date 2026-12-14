using Forum.BuildingBlocks.Domain;
using Forum.BuildingBlocks.Messaging;
using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Forum.Moderation.Api.Domain.Reports;
using Microsoft.EntityFrameworkCore;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

// Reported users and their reports, the local copies of posts and blocked users, and the outbox and inbox
// of integration events. Tables and columns are snake_case. It is the unit of work of the reported users
// repository.
public sealed class ModerationDbContext(DbContextOptions<ModerationDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<ReportedUser> ReportedUsers => Set<ReportedUser>();

    public DbSet<PostSnapshot> PostSnapshots => Set<PostSnapshot>();

    public DbSet<BlockedUser> BlockedUsers => Set<BlockedUser>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default) =>
        DbContextExtensions.TrySaveChangesAsync(this, cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ModerationDbContext).Assembly).ApplyMessaging();
}
