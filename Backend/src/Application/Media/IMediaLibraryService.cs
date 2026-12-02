using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Application.Media;

/// <summary>The one library of pictures and videos that the content of every feature places.</summary>
public interface IMediaLibraryService
{
    /// <summary>Every media item not removed, newest upload first; only those of <paramref name="origin"/> when given.</summary>
    Task<IReadOnlyList<MediaSummary>> GetMediaAsync(MediaOrigin? origin = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores a picture (PNG, JPEG, WebP, GIF; up to 5 MB and 4096 × 4096 pixels) or a video (WebM, MP4; up to 100 MB)
    /// in the subfolder of <paramref name="origin"/>. The type is detected from the content.
    /// </summary>
    Task<MediaResult<MediaSummary>> UploadMediaAsync(string? name, MediaOrigin origin, Stream content,
        CancellationToken cancellationToken = default);

    /// <summary>Removes media that no feature's current content uses, and deletes its file.</summary>
    Task<MediaOutcome> RemoveMediaAsync(Guid mediaId, CancellationToken cancellationToken = default);

    /// <summary>Opens the stored file of media not removed, or returns <see langword="null"/>.</summary>
    Task<MediaContent?> OpenMediaAsync(Guid mediaId, CancellationToken cancellationToken = default);
}
