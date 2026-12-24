using Marten;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.News;

/// <summary>
/// Reads the stories active now and keeps the characters' read marks. The server keeps no timer for a story's start or
/// end: each feed says how long until the next one, and the client reads the feed again then.
/// </summary>
internal sealed class NewsFeedService(
    AttributedSessionFactory sessions,
    IContentBlockService contentBlocks,
    TimeProvider timeProvider) : INewsFeedService
{
    public async Task<NewsFeed> GetFeedAsync(NewsReader reader, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var now = NewsStoryTimes.ToStoredPrecision(timeProvider.GetUtcNow());
        var active = await session.Query<NewsStoryDocument>()
            .Where(story => story.NetworkId == reader.NetworkId)
            .ActiveAt(now)
            .LatestStartFirst()
            .ToListAsync(cancellationToken);
        var nextToStart = await session.Query<NewsStoryDocument>()
            .Where(story => story.NetworkId == reader.NetworkId && story.StartsAtUtc > now)
            .OrderBy(story => story.StartsAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        var readVersions = await ReadVersionsAsync(session, reader.CharacterId, active, cancellationToken);
        var summaries = await session.SummarizeAsync(active, now, cancellationToken);
        return new NewsFeed(
            [.. active.Zip(summaries, (story, summary) =>
                new NewsFeedItem(summary, IsRead(readVersions, story), story.Version))],
            NextChangeInSeconds(active, nextToStart, now));
    }

    public async Task<NewsFeedStory?> GetStoryAsync(NewsReader reader, Guid storyId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var now = timeProvider.GetUtcNow();
        if (await FindActiveAsync(session, reader, storyId, now, cancellationToken) is not { } story)
        {
            return null;
        }

        var readVersions = await ReadVersionsAsync(session, reader.CharacterId, [story], cancellationToken);
        var summaries = await session.SummarizeAsync([story], now, cancellationToken);
        return new NewsFeedStory(summaries[0], IsRead(readVersions, story), story.Version,
            await contentBlocks.BuildAsync(story.Body, cancellationToken));
    }

    public async Task<NewsFeed?> MarkReadAsync(NewsReader reader, Guid storyId, long version,
        CancellationToken cancellationToken = default) =>
        await LostRaces.RetriedAsync(() => MarkReadOnceAsync(reader, storyId, version, cancellationToken))
            ? await GetFeedAsync(reader, cancellationToken)
            : null;

    /// <returns>Whether the story is active now on the reader's network.</returns>
    private async Task<bool> MarkReadOnceAsync(NewsReader reader, Guid storyId, long version,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(reader.CharacterId.ToString("D"));
        var now = timeProvider.GetUtcNow();
        if (await FindActiveAsync(session, reader, storyId, now, cancellationToken) is not { } story)
        {
            return false;
        }

        // A version that does not exist yet must not mark a later edit read.
        var readVersion = Math.Min(version, story.Version);
        var markId = NewsFeedRules.ReadMarkId(reader.CharacterId, storyId);
        var known = await session.LoadAsync<NewsReadMarkDocument>(markId, cancellationToken);
        if (known is null || known.StoryVersion < readVersion)
        {
            session.Events.Append(markId, new NewsStoryRead(markId, reader.CharacterId, storyId, readVersion, now));
            await session.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    private static async Task<NewsStoryDocument?> FindActiveAsync(IQuerySession session, NewsReader reader, Guid storyId,
        DateTimeOffset now, CancellationToken cancellationToken) =>
        await session.LoadAsync<NewsStoryDocument>(storyId, cancellationToken) is { } story &&
        story.NetworkId == reader.NetworkId &&
        NewsStoryTimes.IsActiveAt(story.StartsAtUtc, story.EndsAtUtc, NewsStoryTimes.ToStoredPrecision(now))
            ? story
            : null;

    private static async Task<IReadOnlyDictionary<Guid, long>> ReadVersionsAsync(IQuerySession session, Guid characterId,
        IReadOnlyCollection<NewsStoryDocument> stories, CancellationToken cancellationToken)
    {
        Guid[] markIds = [.. stories.Select(story => NewsFeedRules.ReadMarkId(characterId, story.Id))];
        return markIds.Length == 0
            ? new Dictionary<Guid, long>()
            : (await session.LoadManyAsync<NewsReadMarkDocument>(cancellationToken, markIds))
                .ToDictionary(mark => mark.StoryId, mark => mark.StoryVersion);
    }

    private static bool IsRead(IReadOnlyDictionary<Guid, long> readVersions, NewsStoryDocument story) =>
        readVersions.TryGetValue(story.Id, out var readVersion) && readVersion >= story.Version;

    private static int? NextChangeInSeconds(IReadOnlyCollection<NewsStoryDocument> active, NewsStoryDocument? nextToStart,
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
