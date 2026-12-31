namespace SciFiLarpNetwork.Management.Api.News;

/// <summary>How a hacker planted a story (SPEC-56).</summary>
/// <param name="Difficulty">The difficulty of the challenge they won.</param>
/// <param name="HackerLevel">Their hacking level when they won it.</param>
internal sealed record NewsStoryPlantingProperties(
    NewsCharacterProperties Hacker,
    DateTimeOffset PlantedAtUtc,
    int Difficulty,
    int HackerLevel);
