using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.News;

internal static class PlantedStories
{
    extension(IQuerySession session)
    {
        /// <summary>Whether a story the hacker planted on the network is online at <paramref name="time"/>.</summary>
        public Task<bool> HasLivePlantedStoryAsync(Guid hackerId, Guid networkId, DateTimeOffset time,
            CancellationToken cancellationToken) =>
            session.Query<NewsStoryDocument>()
                .Where(story => story.NetworkId == networkId && story.Planting!.HackerId == hackerId)
                .ActiveAt(time)
                .AnyAsync(cancellationToken);
    }
}
