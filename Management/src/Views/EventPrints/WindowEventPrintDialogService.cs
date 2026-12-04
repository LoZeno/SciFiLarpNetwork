using Avalonia.Controls;
using Avalonia.Platform.Storage;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.EventPrints;
using SciFiLarpNetwork.Management.Views.Players;

namespace SciFiLarpNetwork.Management.Views.EventPrints;

/// <summary>Shows the event printing screen's dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowEventPrintDialogService(Func<Window> owner) : IEventPrintDialogService
{
    public Task ShowEntryEditorAsync(EventPrintEntryEditorViewModel editor) =>
        new EventPrintEntryEditorWindow(editor).ShowDialog(owner());

    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(owner());

    public async Task<IEventPrintFolder?> PickFolderAsync(string title)
    {
        var folders = await owner().StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        });
        return folders.Count == 0 ? null : new StorageFolder(folders[0]);
    }

    /// <remarks>The file stays in the temporary folder, because the viewer may read it after this returns.</remarks>
    public async Task<bool> PreviewPdfAsync(byte[] pdf, string fileName)
    {
        var path = Path.Combine(new PdfPreviewFolders(Path.GetTempPath()).Create().FullName, fileName);
        await File.WriteAllBytesAsync(path, pdf);
        return await owner().Launcher.LaunchFileInfoAsync(new FileInfo(path));
    }

    /// <summary>A chosen folder; a local folder is written directly, so a file of the same name is replaced.</summary>
    private sealed class StorageFolder(IStorageFolder folder) : IEventPrintFolder
    {
        public async Task SaveAsync(string fileName, byte[] pdf)
        {
            if (folder.TryGetLocalPath() is { } path)
            {
                await File.WriteAllBytesAsync(Path.Combine(path, fileName), pdf);
                return;
            }

            var file = await folder.CreateFileAsync(fileName)
                       ?? throw new IOException("The folder cannot hold new files.");
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(pdf);
        }
    }
}
