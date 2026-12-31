namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>What a change of a story saved; a repeated request gets the first one's answer.</summary>
public sealed record SavedBreachStoryProperties(Guid StoryId, long Version);
