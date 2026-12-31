namespace SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;

/// <summary>A hacker changed the story's title or body from inside a breach of its network (WEBFORM-14).</summary>
/// <param name="CharacterId">The hacker.</param>
/// <param name="Body">The Markdown body exactly as typed.</param>
/// <param name="MediaIds">The library media the body uses, each once, in the order they first appear.</param>
public sealed record NewsStoryHacked(
    Guid StoryId,
    Guid NetworkId,
    Guid CharacterId,
    string Title,
    string Body,
    IReadOnlyList<Guid> MediaIds,
    DateTimeOffset OccurredAtUtc);
