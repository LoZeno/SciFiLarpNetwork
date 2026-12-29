using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal sealed class BreachMediaService(
    AttributedSessionFactory sessions,
    IEnumerable<IBreachMediaSource> sources,
    IMediaLibraryService library) : IBreachMediaService
{
    public async Task<MediaContent?> OpenAsync(OpenBreach breach, Guid mediaId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        foreach (var source in sources)
        {
            if (await source.ShowsAsync(session, breach, mediaId, cancellationToken))
            {
                return await library.OpenMediaAsync(mediaId, cancellationToken);
            }
        }

        return null;
    }
}
