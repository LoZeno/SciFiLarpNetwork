using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.News;

/// <summary>The flag and the record of the check are saved in one commit, so the log never misses who set a flag.</summary>
internal sealed class NewsStoryCheckService(
    AttributedSessionFactory sessions,
    ICharacterGameFlagService gameFlags,
    TimeProvider timeProvider) : INewsStoryCheckService
{
    public async Task<NewsStoryCheckOutcome> CheckAsync(NewsReader reader, Guid deviceId, Guid storyId,
        CancellationToken cancellationToken = default) =>
        await gameFlags.GetLevelWithAccessAsync(reader.CharacterId, GameFlag.ImprovesCybersecurity, cancellationToken)
            is { } level
            ? await LostRaces.RetriedAsync(() => CheckOnceAsync(reader, deviceId, storyId, level, cancellationToken))
            : NewsStoryCheckOutcome.NotAllowed;

    private async Task<NewsStoryCheckOutcome> CheckOnceAsync(NewsReader reader, Guid deviceId, Guid storyId, int level,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(reader.CharacterId.ToString("D"));
        var now = timeProvider.GetUtcNow();
        var stream = await session.Events.FetchForWriting<NewsStoryDocument>(storyId, cancellationToken);
        if (stream.Aggregate is not { } story || !story.IsActiveOn(reader.NetworkId, now))
        {
            return NewsStoryCheckOutcome.NotActive;
        }

        var isProvenFake = FakeNewsRules.IsProvenFake(story.Planting?.HackerLevel, level);
        if (isProvenFake && story.FakeFlag is null)
        {
            stream.AppendOne(new NewsStoryFlagged(storyId, story.NetworkId, reader.CharacterId, now));
        }

        var checksId = FakeNewsRules.ChecksId(reader.CharacterId, storyId);
        session.Events.Append(checksId, new NewsStoryChecked(checksId, storyId, story.NetworkId, reader.CharacterId,
            deviceId, story.Title, level, isProvenFake, now));
        await session.SaveChangesAsync(cancellationToken);
        return isProvenFake ? NewsStoryCheckOutcome.ProvenFake : NewsStoryCheckOutcome.NoProof;
    }
}
