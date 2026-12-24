namespace SciFiLarpNetwork.Backend.Application.News;

/// <param name="IsRead">Whether the character has read the story as it is now; an edit makes it unread again.</param>
public sealed record NewsFeedItem(NewsStorySummary Story, bool IsRead);
