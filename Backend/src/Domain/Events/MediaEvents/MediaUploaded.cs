using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Domain.Events.MediaEvents;

/// <summary>
/// Records the uploaded file's facts only; its bytes are kept in the origin's subfolder of the media folder, named by
/// the identifier.
/// </summary>
/// <param name="Width">The picture's width in pixels; <see langword="null"/> for a video.</param>
/// <param name="Height">The picture's height in pixels; <see langword="null"/> for a video.</param>
public sealed record MediaUploaded(
    Guid MediaId,
    MediaOrigin Origin,
    string Name,
    string MediaType,
    MediaKind Kind,
    long ByteCount,
    int? Width,
    int? Height,
    DateTimeOffset OccurredAtUtc);
