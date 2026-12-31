namespace SciFiLarpNetwork.Backend.Api.NewsFeeds;

/// <param name="IsProvenFake">Whether the story is now flagged as fake. <see langword="false"/> never tells why.</param>
public sealed record NewsStoryCheckProperties(bool IsProvenFake);
