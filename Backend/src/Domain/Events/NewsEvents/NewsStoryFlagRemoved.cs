namespace SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;

/// <summary>An administrator took the <b>Flagged as fake</b> mark away (SPEC-71).</summary>
/// <param name="Title">The headline at that moment.</param>
public sealed record NewsStoryFlagRemoved(Guid StoryId, Guid NetworkId, string Title, DateTimeOffset OccurredAtUtc);
