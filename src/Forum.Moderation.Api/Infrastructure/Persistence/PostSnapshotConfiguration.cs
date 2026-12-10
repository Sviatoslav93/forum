using Forum.Moderation.Api.Domain;
using Forum.Moderation.Api.Domain.PostSnapshots;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Forum.Moderation.Api.Infrastructure.Persistence;

internal sealed class PostSnapshotConfiguration : IEntityTypeConfiguration<PostSnapshot>
{
    public void Configure(EntityTypeBuilder<PostSnapshot> builder)
    {
        builder.ToTable("post_snapshots");
        builder.HasKey(s => s.PostId);

        builder
            .Property(s => s.PostId)
            .HasColumnName("post_id")
            .HasConversion(id => id.Value, value => PostId.From(value))
            .ValueGeneratedNever();

        builder
            .Property(s => s.AuthorId)
            .HasColumnName("author_id")
            .HasConversion(id => id.Value, value => UserId.From(value));

        // Up to Discussions' AuthorName.MaxLength. Null for snapshots taken before PostCreated carried it.
        builder.Property(s => s.AuthorName).HasColumnName("author_name").HasMaxLength(256);
        builder.Property(s => s.Content).HasColumnName("content");
        builder.Property(s => s.CreatedAt).HasColumnName("created_at");
    }
}
