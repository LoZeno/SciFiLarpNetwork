namespace SciFiLarpNetwork.Backend.Application.News;

/// <summary>How a hacker planted a story (SPEC-56). For game masters only.</summary>
/// <param name="Hacker">The real author.</param>
/// <param name="Difficulty">The hacking difficulty the story got.</param>
/// <param name="HackerLevel">The hacker's hacking level when the challenge was won.</param>
public sealed record NewsStoryPlanting(NewsCharacter Hacker, DateTimeOffset PlantedAtUtc, int Difficulty, int HackerLevel);
