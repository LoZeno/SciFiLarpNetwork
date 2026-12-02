using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Api.Media;

public static class MediaLimits
{
    /// <summary>Room for the largest video plus the form's name and origin fields and boundaries.</summary>
    public const long MaximumUploadRequestBytes = MediaFormats.MaximumByteCount + (1024 * 1024);

    public static readonly IReadOnlyList<string> PictureMediaTypes = ["image/png", "image/jpeg", "image/webp", "image/gif"];

    public static readonly IReadOnlyList<string> VideoMediaTypes = ["video/webm", "video/mp4"];
}
