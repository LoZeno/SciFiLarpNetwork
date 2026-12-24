namespace SciFiLarpNetwork.Backend.Api.NewsFeeds;

/// <param name="NextChangeInSeconds">When to read the feed again, because a story starts or ends then; absent when
/// nothing is coming. Seconds and not a time, because the device's clock may be wrong.</param>
public sealed record NewsFeedProperties(int UnreadCount, int? NextChangeInSeconds);
