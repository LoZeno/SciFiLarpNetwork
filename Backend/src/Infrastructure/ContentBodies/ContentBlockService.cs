using Marten;
using SciFiLarpNetwork.Backend.Application.ContentBodies;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Common.ContentMarkdown;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;

internal sealed class ContentBlockService(AttributedSessionFactory sessions) : IContentBlockService
{
    public async Task<IReadOnlyList<ContentBlock>> BuildAsync(string body, CancellationToken cancellationToken = default)
    {
        var document = ContentMarkdown.Parse(body);
        var kinds = await KindsAsync(ContentBodyMedia.MediaIds(document), cancellationToken);
        return new ContentBlockBuilder(id => kinds.TryGetValue(id, out var kind) ? kind : null).Build(document);
    }

    private async Task<Dictionary<Guid, ContentMediaKind>> KindsAsync(Guid[] mediaIds, CancellationToken cancellationToken)
    {
        if (mediaIds.Length == 0)
        {
            return [];
        }

        await using var query = sessions.QuerySession();
        return (await query.LoadManyAsync<MediaDocument>(cancellationToken, mediaIds))
            .Where(media => !media.IsRemoved)
            .ToDictionary(
                media => media.Id,
                media => media.Kind == MediaKind.Video ? ContentMediaKind.Video : ContentMediaKind.Picture);
    }
}
