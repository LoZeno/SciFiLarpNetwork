using Marten;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.News;

/// <summary>A network's stories active now, for the player feed and for a hacker in a breached network.</summary>
/// <param name="Stories">Latest start first.</param>
/// <param name="NextChangeInSeconds">Whole seconds until a story starts or ends, at most an hour;
/// <see langword="null"/> when none will.</param>
internal sealed record ActiveNews(IReadOnlyList<NewsStoryDocument> Stories, int? NextChangeInSeconds)
{
    public static async Task<ActiveNews> ListAsync(IQuerySession session, Guid networkId, DateTimeOffset time,
        CancellationToken cancellationToken)
    {
        var now = NewsStoryTimes.ToStoredPrecision(time);
        var active = await session.Query<NewsStoryDocument>()
            .Where(story => story.NetworkId == networkId)
            .ActiveAt(now)
            .LatestStartFirst()
            .ToListAsync(cancellationToken);
        var nextToStart = await session.Query<NewsStoryDocument>()
            .Where(story => story.NetworkId == networkId && story.StartsAtUtc > now)
            .OrderBy(story => story.StartsAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        return new ActiveNews(active, SecondsUntilNextChange(active, nextToStart, now));
    }

    /// <returns><see langword="null"/> when the story is not active on the network at that time.</returns>
    public static async Task<NewsStoryDocument?> FindAsync(IQuerySession session, Guid networkId, Guid storyId,
        DateTimeOffset time, CancellationToken cancellationToken) =>
        await session.LoadAsync<NewsStoryDocument>(storyId, cancellationToken) is { } story
        && story.IsActiveOn(networkId, time)
            ? story
            : null;

    private static int? SecondsUntilNextChange(IReadOnlyCollection<NewsStoryDocument> active, NewsStoryDocument? nextToStart,
        DateTimeOffset now)
    {
        List<DateTimeOffset> changes = [.. active.Select(story => story.EndsAtUtc)];
        if (nextToStart is not null)
        {
            changes.Add(nextToStart.StartsAtUtc);
        }

        return changes.Count == 0 ? null : NewsFeedRules.SecondsUntil(changes.Min(), now);
    }
}
