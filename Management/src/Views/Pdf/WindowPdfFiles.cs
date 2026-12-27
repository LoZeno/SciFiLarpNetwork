using Avalonia.Controls;
using Avalonia.Platform.Storage;
using SciFiLarpNetwork.Management.Views.Players;

namespace SciFiLarpNetwork.Management.Views.Pdf;

/// <summary>Saves and opens PDFs for the dialogs over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowPdfFiles(Func<Window> owner)
{
    /// <summary>The dialog on top, or the owner when no dialog is open.</summary>
    public Window ActiveWindow
    {
        get
        {
            var main = owner();
            return main.OwnedWindows.LastOrDefault(window => window.IsVisible) ?? main;
        }
    }

    /// <summary>
    /// Asks where to save a PDF, then makes it with <paramref name="print"/> and saves it there. Nothing is printed
    /// when the user cancels.
    /// </summary>
    /// <returns><see langword="false"/> when the user cancels.</returns>
    /// <remarks>
    /// The picker is owned by the active window, because printing cards opens it from a dialog. A local file is locked
    /// before printing but emptied only once the PDF is made, so a locked file fails before anything is printed and a
    /// refused print keeps the old content; a file this call created is removed again when the print fails.
    /// </remarks>
    public async Task<bool> SaveAsync(Func<Task<byte[]>> print, string suggestedFileName, string fileTypeName)
    {
        var file = await ActiveWindow.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "pdf",
            FileTypeChoices = [new FilePickerFileType(fileTypeName) { Patterns = ["*.pdf"], MimeTypes = ["application/pdf"] }]
        });
        if (file is null)
        {
            return false;
        }

        if (file.TryGetLocalPath() is { } path)
        {
            await new PdfFileWriter(path).WriteAsync(print);
        }
        else
        {
            var pdf = await print();
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(pdf);
        }

        return true;
    }

    /// <summary>Opens the PDF in the computer's default PDF viewer.</summary>
    /// <returns><see langword="false"/> when no viewer could open it.</returns>
    /// <remarks>The file stays in the temporary folder, because the viewer may read it after this returns.</remarks>
    public async Task<bool> PreviewAsync(byte[] pdf, string fileName)
    {
        var path = Path.Combine(new PdfPreviewFolders(Path.GetTempPath()).Create().FullName, fileName);
        await File.WriteAllBytesAsync(path, pdf);
        return await owner().Launcher.LaunchFileInfoAsync(new FileInfo(path));
    }
}
