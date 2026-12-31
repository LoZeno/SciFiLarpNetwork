namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

/// <summary>A news story the hacker can change in the breach.</summary>
/// <param name="Level">The hacking difficulty that was beaten.</param>
public sealed record OpenedBreachStory(Guid StoryId, int Level);
