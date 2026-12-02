using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Media;

internal static class MediaMappings
{
    extension(MediaDocument media)
    {
        public MediaSummary ToSummary(AdministratorNames administrators) =>
            new(media.Id, media.Name, media.Origin, media.MediaType, media.Kind, media.ByteCount, media.Width,
                media.Height, media.UploadedAtUtc, administrators.Describe(media.UploadedBy));
    }
}
