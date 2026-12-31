namespace SciFiLarpNetwork.Backend.Application.News;

/// <param name="ChangedAtUtc">The hacker's latest change of the story.</param>
public sealed record NewsStoryHackerChange(NewsCharacter Hacker, DateTimeOffset ChangedAtUtc);
