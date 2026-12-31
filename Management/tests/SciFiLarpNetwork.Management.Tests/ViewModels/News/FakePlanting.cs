namespace SciFiLarpNetwork.Management.Tests.ViewModels.News;

/// <summary>How a hacker planted a story of the fake API (SPEC-56).</summary>
internal sealed record FakePlanting(Guid HackerId, DateTimeOffset PlantedAt, int Difficulty, int HackerLevel);
