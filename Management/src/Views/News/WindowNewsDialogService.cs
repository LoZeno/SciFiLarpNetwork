using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Media;
using SciFiLarpNetwork.Management.ViewModels.News;
using SciFiLarpNetwork.Management.Views.Media;

namespace SciFiLarpNetwork.Management.Views.News;

/// <summary>Shows the news dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowNewsDialogService(Func<Window> owner) : INewsDialogService
{
    private readonly WindowMediaDialogService _media = new(owner);

    public Task ShowStoryEditorAsync(NewsEditorViewModel editor) =>
        new NewsEditorWindow(editor).ShowDialog(owner());

    public Task ShowMediaLibraryAsync(MediaLibraryViewModel library) => _media.ShowMediaLibraryAsync(library);

    public Task<bool> ConfirmAsync(ConfirmationRequest request) => _media.ConfirmAsync(request);

    public Task<PickedMediaFile?> PickMediaFileAsync(long maximumByteCount) => _media.PickMediaFileAsync(maximumByteCount);
}
