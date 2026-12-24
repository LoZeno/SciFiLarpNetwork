using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.News;

public partial class NewsReadMarkProjection : SingleStreamProjection<NewsReadMarkDocument, Guid>
{
    public NewsReadMarkProjection()
    {
        IncludeType<NewsStoryRead>();
    }

    /// <remarks>
    /// Keeps the highest version, because two devices can save their reads in the other order: a read of an older version
    /// may be saved after one of the edit.
    /// </remarks>
    public override NewsReadMarkDocument? Evolve(NewsReadMarkDocument? snapshot, Guid id, IEvent e) =>
        e.Data is NewsStoryRead read
            ? new NewsReadMarkDocument(read.ReadMarkId, read.CharacterId, read.StoryId,
                Math.Max(read.StoryVersion, snapshot?.StoryVersion ?? 0))
            : snapshot;
}
