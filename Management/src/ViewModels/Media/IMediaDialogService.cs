namespace SciFiLarpNetwork.Management.ViewModels.Media;

/// <summary>Shows the media library dialog and the dialogs it opens. Each task completes when its dialog closes.</summary>
public interface IMediaDialogService
{
    Task ShowMediaLibraryAsync(MediaLibraryViewModel library);

    Task<bool> ConfirmAsync(ConfirmationRequest request);

    /// <summary>
    /// Lets the user choose a picture or video file and returns it, reading at most one byte more than
    /// <paramref name="maximumByteCount"/>; <see langword="null"/> when the user cancels.
    /// </summary>
    Task<PickedMediaFile?> PickMediaFileAsync(long maximumByteCount);
}
