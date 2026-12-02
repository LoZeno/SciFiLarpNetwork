namespace SciFiLarpNetwork.Backend.Application.Media;

public enum MediaOutcome
{
    Succeeded,
    NotFound,
    InvalidName,

    /// <summary>The origin is not one of the fixed list.</summary>
    InvalidOrigin,

    /// <summary>The file is not a PNG, JPEG, WebP, or GIF picture, or a WebM or MP4 video.</summary>
    InvalidFile,

    TooLarge,
    DimensionsTooLarge,

    /// <summary>A feature's current content uses the media.</summary>
    InUse,

    /// <summary>Content started using the media since the removal read it.</summary>
    ConcurrentChange
}
