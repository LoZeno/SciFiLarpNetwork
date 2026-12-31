namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>A hacker's change of a story. Nothing else of the story can be changed.</summary>
/// <param name="ExpectedVersion">The story version the hacker read.</param>
/// <param name="Body">The Markdown body, stored exactly as typed.</param>
public sealed record BreachStoryChange(long ExpectedVersion, string? Title, string? Body);
