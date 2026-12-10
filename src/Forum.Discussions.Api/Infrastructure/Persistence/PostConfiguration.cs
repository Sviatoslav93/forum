using Forum.Discussions.Api.Domain;
using Forum.Discussions.Api.Domain.Posts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Forum.Discussions.Api.Infrastructure.Persistence;

internal sealed class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> builder)
    {
        builder.ToTable("posts");
        builder.HasKey(p => p.Id);

        builder
            .Property(p => p.Id)
            .HasColumnName("id")
            .HasConversion(id => id.Value, value => PostId.From(value))
            .ValueGeneratedNever();

        builder
            .Property(p => p.AuthorId)
            .HasColumnName("author_id")
            .HasConversion(id => id.Value, value => UserId.From(value));

        // Values in the table were validated when they were written.
        builder
            .Property(p => p.AuthorName)
            .HasColumnName("author_name")
            .HasMaxLength(AuthorName.MaxLength)
            .HasConversion(name => name.Value, value => AuthorName.Create(value).Value);

        builder
            .Property(p => p.Content)
            .HasColumnName("content")
            .HasMaxLength(PostContent.MaxLength)
            .HasConversion(content => content.Value, value => PostContent.Create(value).Value);

        builder.Property(p => p.CreatedAt).HasColumnName("created_at");

        // An author's own posts (the count on their account page).
        builder.HasIndex(p => p.AuthorId);

        builder.Ignore(p => p.DomainEvents);
    }
}
