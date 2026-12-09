using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Forum.BuildingBlocks.Messaging.Inbox;

/// <summary>
/// A record that one consumer has handled one integration event. It is written in the same transaction as
/// the consumer's own changes, so a redelivered event is recognised and skipped.
/// </summary>
public sealed class InboxMessage
{
    /// <summary>The event's <see cref="Forum.Contracts.IIntegrationEvent.EventId"/>.</summary>
    public Guid MessageId { get; init; }

    /// <summary>The consumer's type name: two consumers of one event each record it.</summary>
    public required string Consumer { get; init; }

    public DateTimeOffset ProcessedAt { get; init; }
}

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("inbox_messages");
        builder.HasKey(m => new { m.MessageId, m.Consumer });
        builder.Property(m => m.MessageId).HasColumnName("message_id");
        builder.Property(m => m.Consumer).HasColumnName("consumer").HasMaxLength(200);
        builder.Property(m => m.ProcessedAt).HasColumnName("processed_at");
    }
}
