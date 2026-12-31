using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.News;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>The pictures and videos of the stories active now on the breached network.</summary>
internal sealed class BreachNewsMedia(TimeProvider timeProvider) : IBreachMediaSource
{
    public async Task<bool> ShowsAsync(IQuerySession session, OpenBreach breach, Guid mediaId,
        CancellationToken cancellationToken) =>
        await session.FindOpenBreachAsync(breach, cancellationToken) is not null
        && await session.Query<NewsStoryDocument>()
            .Where(story => story.NetworkId == breach.NetworkId && story.MediaIds.Contains(mediaId))
            .ActiveAt(timeProvider.GetUtcNow())
            .AnyAsync(cancellationToken);
}
