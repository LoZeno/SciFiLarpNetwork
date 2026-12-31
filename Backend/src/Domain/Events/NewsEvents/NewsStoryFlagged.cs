namespace SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;

/// <summary>A character proved that the story is fake, so every reader sees it flagged (SPEC-71).</summary>
/// <param name="CharacterId">Who flagged it. No answer to a player may tell it.</param>
public sealed record NewsStoryFlagged(Guid StoryId, Guid NetworkId, Guid CharacterId, DateTimeOffset OccurredAtUtc);
