namespace Forum.Moderation.Api.Domain.Reports;

/// <summary>What kind of problem the reporter sees. Stored and sent by name.</summary>
public enum ReasonCategory
{
    Spam,
    Harassment,
    HateSpeech,
    Other,
}
