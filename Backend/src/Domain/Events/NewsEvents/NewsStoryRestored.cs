namespace SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;

/// <summary>An administrator put back the title and body from before the first of the hackers' changes.</summary>
/// <param name="Body">The Markdown body that was put back.</param>
/// <param name="MediaIds">The library media the body uses, each once, in the order they first appear.</param>
/// <param name="ReplacedTitle">The hackers' headline.</param>
public sealed record NewsStoryRestored(
    Guid StoryId,
    Guid NetworkId,
    string Title,
    string Body,
    IReadOnlyList<Guid> MediaIds,
    string ReplacedTitle,
    DateTimeOffset OccurredAtUtc);
