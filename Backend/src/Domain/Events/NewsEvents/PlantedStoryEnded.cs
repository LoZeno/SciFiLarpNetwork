namespace SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;

/// <summary>An administrator took a planted story offline before its life was over (SPEC-56).</summary>
/// <param name="EndsAtUtc">The story's new end, the moment of the command.</param>
public sealed record PlantedStoryEnded(Guid StoryId, Guid NetworkId, DateTimeOffset EndsAtUtc, DateTimeOffset OccurredAtUtc);
