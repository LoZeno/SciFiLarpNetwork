using Marten;
using SciFiLarpNetwork.Backend.Domain.Events.MediaEvents;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Media;

/// <summary>
/// Loads the media a save of content places. Media the content did not use before is told it is now used, in the same
/// session as the content, so a removal decided on the media's older version conflicts instead of removing media the
/// content now shows (see <see cref="MediaLibraryService.RemoveMediaAsync"/>).
/// </summary>
/// <remarks>
/// That media is fetched with <c>FetchForExclusiveWriting</c>, which locks its stream until the session commits. Many
/// saves placing one item at the same moment then take turns instead of failing on each other's version, while a removal,
/// which fetches the media optimistically, still fails once a save got in first. The streams are locked in identifier
/// order, so two saves placing the same items never wait for each other in a circle. The time is read before any lock,
/// so a test clock that holds a save at its time read does not also hold that save's media locks. A real clock never
/// waits, so production does not depend on this order.
/// </remarks>
internal sealed class MediaReferences(StreamLocks streamLocks, TimeProvider timeProvider)
{
    /// <summary>
    /// Checks the rules of placed media that need stored data, shared by every feature that places media: each item is
    /// in the library, and only videos carry options. Media the content did not use before is told it is now used.
    /// </summary>
    /// <param name="alreadyUsed">The media the content's saved version places.</param>
    /// <returns>The first problem, or <see langword="null"/> when the media can be placed.</returns>
    public async Task<ContentBodyProblem?> PlaceAsync(
        IDocumentSession session,
        MediaUser usedBy,
        Guid contentId,
        IReadOnlyList<ContentMediaEmbed> embeds,
        IReadOnlyCollection<Guid> alreadyUsed,
        CancellationToken cancellationToken)
    {
        var reference = new Reference(usedBy, contentId, timeProvider.GetUtcNow());
        if (await ReferenceAsync(session, reference, embeds.Select(embed => embed.MediaId), alreadyUsed,
                cancellationToken) is not { } media)
        {
            return ContentBodyProblem.UnknownMedia;
        }

        return embeds.Any(embed => embed.Options != ContentVideoOptions.None && media[embed.MediaId].Kind == MediaKind.Picture)
            ? ContentBodyProblem.OptionsOnPicture
            : null;
    }

    /// <summary>
    /// Tells the media that content brought back after its removal uses them again. Media removed from the library meanwhile
    /// are left out instead of refusing the content (SPEC-66).
    /// </summary>
    /// <returns>The media still in the library, in the given order.</returns>
    public async Task<Guid[]> PlaceAvailableAsync(
        IDocumentSession session,
        MediaUser usedBy,
        Guid contentId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken)
    {
        var reference = new Reference(usedBy, contentId, timeProvider.GetUtcNow());
        var available = new HashSet<Guid>();
        foreach (var mediaId in mediaIds.Order())
        {
            if (await LoadAsync(session, reference, mediaId, isAlreadyUsed: false, cancellationToken) is { IsRemoved: false })
            {
                available.Add(mediaId);
            }
        }

        return [.. mediaIds.Where(available.Contains)];
    }

    private async Task<IReadOnlyDictionary<Guid, MediaDocument>?> ReferenceAsync(
        IDocumentSession session,
        Reference reference,
        IEnumerable<Guid> mediaIds,
        IReadOnlyCollection<Guid> alreadyUsed,
        CancellationToken cancellationToken)
    {
        var media = new Dictionary<Guid, MediaDocument>();
        foreach (var mediaId in mediaIds.Distinct().Order())
        {
            if (await LoadAsync(session, reference, mediaId, alreadyUsed.Contains(mediaId), cancellationToken)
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
        Reference reference,
        Guid mediaId,
        bool isAlreadyUsed,
        CancellationToken cancellationToken)
    {
        if (isAlreadyUsed)
        {
            return await session.LoadAsync<MediaDocument>(mediaId, cancellationToken);
        }

        if (await session.LoadAsync<MediaDocument>(mediaId, cancellationToken) is null)
        {
            return null;
        }

        var stream = await streamLocks.FetchForExclusiveWritingAsync<MediaDocument>(session, mediaId, cancellationToken);
        if (stream.Aggregate is { IsRemoved: false })
        {
            stream.AppendOne(new MediaReferenced(mediaId, reference.UsedBy, reference.ContentId, reference.OccurredAtUtc));
        }

        return stream.Aggregate;
    }

    private sealed record Reference(MediaUser UsedBy, Guid ContentId, DateTimeOffset OccurredAtUtc);
}
