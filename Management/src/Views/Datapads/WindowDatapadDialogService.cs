using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Datapads;
using SciFiLarpNetwork.Management.ViewModels.Media;
using SciFiLarpNetwork.Management.Views.Items;
using SciFiLarpNetwork.Management.Views.Media;

namespace SciFiLarpNetwork.Management.Views.Datapads;

/// <summary>
/// Shows the datapad screen's dialogs as modal windows over the window returned by <paramref name="owner"/>. The media
/// library and opening a PDF work as on the news and item screens.
/// </summary>
public sealed class WindowDatapadDialogService(Func<Window> owner) : IDatapadDialogService
{
    private readonly WindowMediaDialogService _media = new(owner);
    private readonly WindowItemDialogService _files = new(owner);

    public Task ShowDatapadEditorAsync(DatapadEditorViewModel editor) => new DatapadEditorWindow(editor).ShowDialog(owner());

    public Task ShowFolderEditorAsync(DatapadFolderEditorViewModel editor) => new DatapadFolderEditorWindow(editor).ShowDialog(owner());

    public Task ShowFileEditorAsync(DatapadFileEditorViewModel editor) => new DatapadFileEditorWindow(editor).ShowDialog(owner());

    public Task<bool> OpenPdfAsync(byte[] pdf, string fileName) => _files.OpenPdfAsync(pdf, fileName);

    public Task ShowMediaLibraryAsync(MediaLibraryViewModel library) => _media.ShowMediaLibraryAsync(library);

    public Task<bool> ConfirmAsync(ConfirmationRequest request) => _media.ConfirmAsync(request);

    public Task<PickedMediaFile?> PickMediaFileAsync(long maximumByteCount) => _media.PickMediaFileAsync(maximumByteCount);
}
