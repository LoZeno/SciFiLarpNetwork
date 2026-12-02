using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Media;

/// <summary>
/// Builds the Siren representations of the media library, also used for the media that content places. Write
/// actions are advertised only when <paramref name="canWrite"/> is set; the server still authorizes and validates
/// every request.
/// </summary>
internal sealed class MediaResources(IApplicationText text, string pathBase, bool canWrite)
{
    public string MediaPath => $"{pathBase}/api/v1/media";

    private string MediaItemPath(Guid mediaId) => $"{MediaPath}/{mediaId:D}";

    private string MediaContentPath(Guid mediaId) => $"{MediaItemPath(mediaId)}/content";

    public SirenEntity<MediaCollectionProperties> MediaCollection(IReadOnlyList<MediaSummary> media, MediaOrigin? origin) =>
        new()
        {
            Class = ["media-collection"],
            Properties = new MediaCollectionProperties(
                text.GetLocalizedText("api.media"),
                text.GetLocalizedText("api.mediaDescription"),
                origin,
                MediaOrigins.All,
                MediaFormats.MaximumPictureByteCount,
                MediaFormats.MaximumVideoByteCount,
                MediaFormats.MaximumPixelDimension,
                MediaTexts.MaximumNameLength,
                MediaLimits.PictureMediaTypes,
                MediaLimits.VideoMediaTypes),
            Entities = media.Select(MediaEntity).ToArray(),
            Links = [new SirenLink { Rel = ["self"], Href = CollectionHref(origin) }],
            Actions =
            [
                new SirenAction
                {
                    Name = "filter-media",
                    Href = MediaPath,
                    Method = "GET",
                    Title = text.GetLocalizedText("api.filterMedia"),
                    Fields = [Field("origin", "text", "media.origin", origin)]
                },
                .. canWrite
                    ?
                    [
                        new SirenAction
                        {
                            Name = "upload-media",
                            Href = MediaPath,
                            Method = "POST",
                            Type = "multipart/form-data",
                            Title = text.GetLocalizedText("api.uploadMedia"),
                            Fields =
                            [
                                Field("name", "text", "media.name", (string?)null),
                                Field("origin", "text", "media.origin", (MediaOrigin?)null),
                                Field("file", "file", "media.file", (string?)null)
                            ]
                        }
                    ]
                    : Array.Empty<SirenAction>()
            ]
        };

    public SirenEntity<MediaSummary> MediaItem(MediaSummary media) =>
        new()
        {
            Class = ["media"],
            Properties = media,
            Links =
            [
                new SirenLink { Rel = ["self"], Href = MediaItemPath(media.MediaId) },
                new SirenLink { Rel = ["collection"], Href = MediaPath },
                ContentLink(media)
            ],
            Actions = canWrite ? [RemoveAction(media)] : null
        };

    /// <summary>A media item as a sub-entity of the library or of content that places it.</summary>
    public SirenSubEntity MediaEntity(MediaSummary media) =>
        new()
        {
            Rel = ["item"],
            Class = ["media"],
            Properties = SirenJson.ToElement(media),
            Links = [new SirenLink { Rel = ["self"], Href = MediaItemPath(media.MediaId) }, ContentLink(media)],
            Actions = canWrite ? [RemoveAction(media)] : null
        };

    private string CollectionHref(MediaOrigin? origin) =>
        origin is { } value ? $"{MediaPath}?origin={MediaOrigins.Name(value)}" : MediaPath;

    private SirenLink ContentLink(MediaSummary media) =>
        new() { Rel = [SirenRelations.MediaContent], Href = MediaContentPath(media.MediaId), Type = media.MediaType };

    private SirenAction RemoveAction(MediaSummary media) =>
        new()
        {
            Name = "remove-media",
            Href = MediaItemPath(media.MediaId),
            Method = "DELETE",
            Title = text.GetLocalizedText("api.removeMedia")
        };

    private SirenField Field<T>(string name, string type, string titleKey, T? value) =>
        new()
        {
            Name = name,
            Type = type,
            Title = text.GetLocalizedText(titleKey),
            Value = value is null ? null : SirenJson.ToElement(value)
        };
}
