using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.News;

/// <summary>
/// A story's current body uses the media, or its body from before hackers changed it, which can still be put back.
/// </summary>
internal sealed class NewsMediaUseCheck : IMediaUseCheck
{
    public Task<bool> IsUsedAsync(IQuerySession session, Guid mediaId, CancellationToken cancellationToken) =>
        session.Query<NewsStoryDocument>().AnyAsync(
            story => story.MediaIds.Contains(mediaId) || story.Hack!.MediaIds.Contains(mediaId), cancellationToken);
}
