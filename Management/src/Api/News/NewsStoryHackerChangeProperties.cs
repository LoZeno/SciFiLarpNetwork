namespace SciFiLarpNetwork.Management.Api.News;

/// <param name="ChangedAtUtc">The hacker's latest change of the story.</param>
internal sealed record NewsStoryHackerChangeProperties(NewsCharacterProperties Hacker, DateTimeOffset ChangedAtUtc);
