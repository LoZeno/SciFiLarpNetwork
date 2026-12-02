namespace SciFiLarpNetwork.Backend.Domain.Media;

/// <param name="Width">The picture's width in pixels; <see langword="null"/> for a video.</param>
/// <param name="Height">The picture's height in pixels; <see langword="null"/> for a video.</param>
public sealed record MediaInfo(string MediaType, MediaKind Kind, int? Width, int? Height);
