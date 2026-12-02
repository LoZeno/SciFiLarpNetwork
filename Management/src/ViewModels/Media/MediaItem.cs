namespace SciFiLarpNetwork.Management.ViewModels.Media;

/// <summary>A library picture or video, as the screens and dialogs show it.</summary>
/// <param name="Origin">The API name of the feature it was uploaded from, such as <c>news</c>.</param>
/// <param name="ContentHref">The advertised address of the file.</param>
/// <param name="RemoveAction">The advertised removal, offered only to administrators.</param>
/// <param name="PictureContent">The downloaded picture; <see langword="null"/> for a video or while not loaded.</param>
public sealed record MediaItem(
    Guid MediaId,
    string Name,
    string Origin,
    string MediaType,
    bool IsVideo,
    long ByteCount,
    int? Width,
    int? Height,
    string? ContentHref,
    Common.Siren.SirenAction? RemoveAction,
    byte[]? PictureContent = null)
{
    public bool IsPicture => !IsVideo;
}
