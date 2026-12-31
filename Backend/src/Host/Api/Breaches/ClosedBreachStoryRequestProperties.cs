namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="Succeeded">Whether the closed request had been carried out; if not, it never will be.</param>
/// <param name="StoryId">The story it changed, when it succeeded.</param>
/// <param name="Version">The story's version after it, when it succeeded.</param>
public sealed record ClosedBreachStoryRequestProperties(bool Succeeded, Guid? StoryId, long? Version);
