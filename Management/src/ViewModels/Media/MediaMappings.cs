using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Media;
using SciFiLarpNetwork.Management.Api.Skills;

namespace SciFiLarpNetwork.Management.ViewModels.Media;

internal static class MediaMappings
{
    public static MediaItem ToMediaItem(SirenSubEntity entity) =>
        ToMediaItem(SirenProperties.Read<MediaProperties>(entity.Properties),
            entity.FindLinkHref(SirenRelations.MediaContent), entity.FindAction("remove-media"));

    public static MediaItem ToMediaItem(SirenEntity entity) =>
        ToMediaItem(SirenProperties.Read<MediaProperties>(entity.Properties),
            entity.FindLinkHref(SirenRelations.MediaContent), entity.FindAction("remove-media"));

    private static MediaItem ToMediaItem(MediaProperties media, string? contentHref, SirenAction? remove) =>
        new(media.MediaId, media.Name, media.Origin, media.MediaType, media.IsVideo, media.ByteCount, media.Width,
            media.Height, contentHref, remove);
}
