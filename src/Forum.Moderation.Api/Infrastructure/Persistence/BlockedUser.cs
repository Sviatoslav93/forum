using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

/// <summary>A row of the blocked-users read model: one per user Identity has blocked.</summary>
public sealed class BlockedUser
{
    public Guid UserId { get; init; }

    public DateTimeOffset BlockedAt { get; init; }
}

internal sealed class BlockedUserConfiguration : IEntityTypeConfiguration<BlockedUser>
{
    public void Configure(EntityTypeBuilder<BlockedUser> builder)
    {
        builder.ToTable("blocked_users");
        // One row per user: the key is what makes blocking idempotent.
        builder.HasKey(b => b.UserId);
        builder.Property(b => b.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(b => b.BlockedAt).HasColumnName("blocked_at");
    }
}
