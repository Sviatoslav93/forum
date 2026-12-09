namespace Forum.Contracts;

/// <summary>
/// A fact one bounded context publishes for others, named in the past tense. Part of the published language.
/// </summary>
public interface IIntegrationEvent
{
    /// <summary>Unique ID of this event, used to skip redelivered messages.</summary>
    Guid EventId { get; }

    DateTimeOffset OccurredAt { get; }
}
