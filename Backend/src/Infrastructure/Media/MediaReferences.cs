using Marten;
using SciFiLarpNetwork.Backend.Domain.Events.MediaEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Media;

/// <summary>
/// Loads the media a save of content places. Media the content did not use before is fetched for writing and told it
/// is now used, in the same session as the content, so a removal decided on the media's older version conflicts
/// instead of removing media the content now shows (see <see cref="MediaLibraryService.RemoveMediaAsync"/>).
/// </summary>
internal sealed class MediaReferences(TimeProvider timeProvider)
{
    /// <summary>
    /// Checks the rules of placed media that need stored data, shared by every feature that places media: each item is
    /// in the library, and only videos carry options. Media the content did not use before is told it is now used.
    /// </summary>
    /// <param name="alreadyUsed">The media the content's saved version places.</param>
    /// <returns>The first problem, or <see langword="null"/> when the media can be placed.</returns>
    public async Task<ContentBodyProblem?> PlaceAsync(
        IDocumentSession session,
        MediaOrigin usedBy,
        Guid contentId,
        IReadOnlyList<ContentMediaEmbed> embeds,
        IReadOnlyCollection<Guid> alreadyUsed,
        CancellationToken cancellationToken)
    {
        if (await ReferenceAsync(session, usedBy, contentId, embeds.Select(embed => embed.MediaId), alreadyUsed,
                cancellationToken) is not { } media)
        {
            return ContentBodyProblem.UnknownMedia;
        }

        return embeds.Any(embed => embed.Options != ContentVideoOptions.None && media[embed.MediaId].Kind == MediaKind.Picture)
            ? ContentBodyProblem.OptionsOnPicture
            : null;
    }

    private async Task<IReadOnlyDictionary<Guid, MediaDocument>?> ReferenceAsync(
        IDocumentSession session,
        MediaOrigin usedBy,
        Guid contentId,
        IEnumerable<Guid> mediaIds,
        IReadOnlyCollection<Guid> alreadyUsed,
        CancellationToken cancellationToken)
    {
        var media = new Dictionary<Guid, MediaDocument>();
        foreach (var mediaId in mediaIds.Distinct())
        {
            if (await LoadAsync(session, usedBy, contentId, mediaId, alreadyUsed.Contains(mediaId), cancellationToken)
                is not { IsRemoved: false } item)
            {
                return null;
            }

            media[mediaId] = item;
        }

        return media;
    }

    private async Task<MediaDocument?> LoadAsync(
        IDocumentSession session,
        MediaOrigin usedBy,
        Guid contentId,
        Guid mediaId,
        bool isAlreadyUsed,
        CancellationToken cancellationToken)
    {
        if (isAlreadyUsed)
        {
            return await session.LoadAsync<MediaDocument>(mediaId, cancellationToken);
        }

        var stream = await session.Events.FetchForWriting<MediaDocument>(mediaId, cancellationToken);
        if (stream.Aggregate is { IsRemoved: false })
        {
            stream.AppendOne(new MediaReferenced(mediaId, usedBy, contentId, timeProvider.GetUtcNow()));
        }

        return stream.Aggregate;
    }
}
