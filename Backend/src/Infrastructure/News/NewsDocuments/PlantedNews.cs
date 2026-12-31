namespace SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

/// <summary>The mark of a story that a hacker planted. It stays whatever happens to the story afterwards.</summary>
/// <param name="Difficulty">The hacking difficulty the story got.</param>
/// <param name="HackerLevel">The hacker's hacking level when the challenge was won.</param>
public sealed record PlantedNews(Guid HackerId, DateTimeOffset PlantedAtUtc, int Difficulty, int HackerLevel);
