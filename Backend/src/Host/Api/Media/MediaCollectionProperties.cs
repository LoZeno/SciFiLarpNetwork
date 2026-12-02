using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Api.Media;

/// <summary>The media library with its upload limits, which clients show where media is uploaded.</summary>
/// <param name="Origin">The origin the list is filtered by; <see langword="null"/> lists every origin.</param>
/// <param name="Origins">Every origin an upload can record and the list can be filtered by.</param>
public sealed record MediaCollectionProperties(
    string Title,
    string Description,
    MediaOrigin? Origin,
    IReadOnlyList<MediaOrigin> Origins,
    long MaximumPictureByteCount,
    long MaximumVideoByteCount,
    int MaximumPixelDimension,
    int MaximumNameLength,
    IReadOnlyList<string> PictureMediaTypes,
    IReadOnlyList<string> VideoMediaTypes);
