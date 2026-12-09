using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Forum.Discussions.Api.Infrastructure.Persistence;

/// <summary>A row of the blocked-authors read model: one per user Identity has blocked.</summary>
public sealed class BlockedAuthor
{
    public Guid UserId { get; init; }

    public DateTimeOffset BlockedAt { get; init; }
}

internal sealed class BlockedAuthorConfiguration : IEntityTypeConfiguration<BlockedAuthor>
{
    public void Configure(EntityTypeBuilder<BlockedAuthor> builder)
    {
        builder.ToTable("blocked_authors");
        // One row per user: the key is what makes blocking idempotent.
        builder.HasKey(b => b.UserId);
        builder.Property(b => b.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(b => b.BlockedAt).HasColumnName("blocked_at");
    }
}
