namespace SciFiLarpNetwork.Backend.Application.News;

/// <summary>Who proved a story fake, and when (SPEC-71). For game masters only.</summary>
public sealed record NewsStoryFlag(NewsCharacter FlaggedBy, DateTimeOffset FlaggedAtUtc);
