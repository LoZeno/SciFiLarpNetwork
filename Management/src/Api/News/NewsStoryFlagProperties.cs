namespace SciFiLarpNetwork.Management.Api.News;

/// <summary>Who proved a planted story fake, and when (SPEC-71).</summary>
internal sealed record NewsStoryFlagProperties(NewsCharacterProperties FlaggedBy, DateTimeOffset FlaggedAtUtc);
