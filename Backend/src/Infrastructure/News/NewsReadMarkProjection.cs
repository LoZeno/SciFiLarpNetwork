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

    public override NewsReadMarkDocument? Evolve(NewsReadMarkDocument? snapshot, Guid id, IEvent e) =>
        e.Data is NewsStoryRead read
            ? new NewsReadMarkDocument(read.ReadMarkId, read.CharacterId, read.StoryId, read.StoryVersion)
            : snapshot;
}
