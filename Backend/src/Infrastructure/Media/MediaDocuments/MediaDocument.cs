using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Infrastructure.Media.MediaDocuments;

/// <summary>
/// The facts of an uploaded file; the bytes are in the subfolder of <see cref="Origin"/>, named by <see cref="Id"/>.
/// </summary>
/// <param name="UploadedBy">The recorded actor of the upload: an administrator account identifier.</param>
public sealed record MediaDocument(
    Guid Id,
    MediaOrigin Origin,
    string Name,
    string MediaType,
    MediaKind Kind,
    long ByteCount,
    int? Width,
    int? Height,
    DateTimeOffset UploadedAtUtc,
    string? UploadedBy,
    bool IsRemoved)
{
    /// <summary>The media stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
