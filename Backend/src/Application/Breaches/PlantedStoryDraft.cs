namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>All that a hacker decides about a story to plant.</summary>
/// <param name="Body">The Markdown body, stored exactly as typed.</param>
/// <param name="Byline">Who players see as the author; any name is allowed.</param>
public sealed record PlantedStoryDraft(string? Title, string? Body, string? Byline);
