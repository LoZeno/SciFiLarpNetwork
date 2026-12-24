namespace SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;

/// <summary>A character opened a news story in the player feed.</summary>
/// <param name="ReadMarkId">The stream, made by <c>NewsFeedRules.ReadMarkId</c>.</param>
/// <param name="StoryVersion">The story version the character read; a later edit makes the story unread again.</param>
public sealed record NewsStoryRead(
    Guid ReadMarkId,
    Guid CharacterId,
    Guid StoryId,
    long StoryVersion,
    DateTimeOffset OccurredAtUtc);
