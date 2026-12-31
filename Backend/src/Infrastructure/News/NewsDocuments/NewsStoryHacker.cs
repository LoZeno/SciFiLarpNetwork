namespace SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

/// <param name="ChangedAtUtc">The hacker's latest change of the story.</param>
public sealed record NewsStoryHacker(Guid CharacterId, DateTimeOffset ChangedAtUtc);
