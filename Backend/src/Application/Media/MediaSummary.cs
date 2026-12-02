using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Application.Media;

/// <param name="Origin">The feature the media was uploaded from; it never limits where the media is used.</param>
/// <param name="Width">The picture's width in pixels; <see langword="null"/> for a video.</param>
/// <param name="Height">The picture's height in pixels; <see langword="null"/> for a video.</param>
/// <param name="UploadedBy">The user name of the uploading administrator, or the recorded actor.</param>
public sealed record MediaSummary(
    Guid MediaId,
    string Name,
    MediaOrigin Origin,
    string MediaType,
    MediaKind Kind,
    long ByteCount,
    int? Width,
    int? Height,
    DateTimeOffset UploadedAtUtc,
    string? UploadedBy);
