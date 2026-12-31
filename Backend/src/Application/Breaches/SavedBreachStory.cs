namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>What a change of a story saved. A repeated request gets the first one's result.</summary>
public sealed record SavedBreachStory(Guid StoryId, long Version);
