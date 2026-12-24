namespace SciFiLarpNetwork.Backend.Application.News;

/// <param name="IsRead">Whether the character has read the story as it is now; an edit makes it unread again.</param>
/// <param name="Version">The story's current version, so a client can tell that the one it shows is old.</param>
public sealed record NewsFeedItem(NewsStorySummary Story, bool IsRead, long Version);
