using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Media;
using SciFiLarpNetwork.Management.ViewModels.Messages;
using SciFiLarpNetwork.Management.Views.Media;

namespace SciFiLarpNetwork.Management.Views.Messages;

/// <summary>Shows the message screen's dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowMessageDialogService(Func<Window> owner) : IMessageDialogService
{
    private readonly WindowMediaDialogService _media = new(owner);

    public Task ShowMessageEditorAsync(MessageEditorViewModel editor) =>
        new MessageEditorWindow(editor).ShowDialog(owner());

    public Task ShowMediaLibraryAsync(MediaLibraryViewModel library) => _media.ShowMediaLibraryAsync(library);

    public Task<bool> ConfirmAsync(ConfirmationRequest request) => _media.ConfirmAsync(request);

    public Task<PickedMediaFile?> PickMediaFileAsync(long maximumByteCount) => _media.PickMediaFileAsync(maximumByteCount);
}
