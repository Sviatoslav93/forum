using System.Text.Json;
using Forum.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Forum.BuildingBlocks.Messaging.Outbox;

/// <summary>
/// An integration event saved in the same transaction as the change that raised it. <see cref="OutboxRelay{TDbContext}"/>
/// publishes unprocessed messages to the broker and sets <see cref="ProcessedAt"/>.
/// </summary>
public sealed class OutboxMessage
{
    /// <summary>The event's own ID (<see cref="IIntegrationEvent.EventId"/>), which consumers dedupe on.</summary>
    public Guid Id { get; init; }

    /// <summary>The contract's type name, e.g. "PostCreated".</summary>
    public required string Type { get; init; }

    /// <summary>The event as JSON (web defaults: camelCase).</summary>
    public required string Payload { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public static OutboxMessage From(IIntegrationEvent integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var type = integrationEvent.GetType();
        return new OutboxMessage
        {
            Id = integrationEvent.EventId,
            Type = type.Name,
            Payload = JsonSerializer.Serialize(integrationEvent, type, JsonSerializerOptions.Web),
            OccurredAt = integrationEvent.OccurredAt,
        };
    }
}

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("outbox_messages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(m => m.Type).HasColumnName("type").HasMaxLength(200);
        builder.Property(m => m.Payload).HasColumnName("payload").HasColumnType("jsonb");
        builder.Property(m => m.OccurredAt).HasColumnName("occurred_at");
        builder.Property(m => m.ProcessedAt).HasColumnName("processed_at");

        // What the relay scans: unpublished messages, oldest first.
        builder.HasIndex(m => m.OccurredAt).HasFilter("processed_at IS NULL");
    }
}
