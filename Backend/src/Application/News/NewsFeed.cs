namespace SciFiLarpNetwork.Backend.Application.News;

/// <param name="Stories">The stories active now on the network, latest start first.</param>
/// <param name="NextChangeInSeconds">Whole seconds until the next start or end of a story on the network, at most an
/// hour; <see langword="null"/> when none is coming.</param>
public sealed record NewsFeed(IReadOnlyList<NewsFeedItem> Stories, int? NextChangeInSeconds)
{
    public int UnreadCount => Stories.Count(story => !story.IsRead);
}
