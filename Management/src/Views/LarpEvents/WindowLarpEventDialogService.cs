using Avalonia.Controls;
using Avalonia.Platform.Storage;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Views.Players;

namespace SciFiLarpNetwork.Management.Views.LarpEvents;

/// <summary>Shows the event screen's dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowLarpEventDialogService(Func<Window> owner) : ILarpEventDialogService
{
    public Task ShowEventEditorAsync(LarpEventEditorViewModel editor) =>
        new LarpEventEditorWindow(editor).ShowDialog(owner());

    public Task ShowDayEditorAsync(DayEditorViewModel editor) =>
        new DayEditorWindow(editor).ShowDialog(owner());

    public Task ShowRegistrationAsync(RegistrationEditorViewModel editor) =>
        new RegistrationWindow(editor).ShowDialog(owner());

    public Task ShowExperienceAsync(ExperienceEditorViewModel editor) =>
        new ExperienceWindow(editor).ShowDialog(owner());

    public Task ShowCloseEventAsync(CloseEventViewModel editor) =>
        new CloseEventWindow(editor).ShowDialog(owner());

    public Task ShowAccessCardPrintAsync(AccessCardPrintViewModel editor) =>
        new AccessCardPrintWindow(editor).ShowDialog(owner());

    /// <remarks>The confirmation can open from the close dialog, so it is owned by the active window.</remarks>
    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(ActiveWindow());

    public Task<bool> ExportPdfAsync(byte[] pdf, string suggestedFileName, string fileTypeName) =>
        SavePdfAsync(() => Task.FromResult(pdf), suggestedFileName, fileTypeName);

    /// <remarks>
    /// The picker is owned by the active window, because printing access cards opens it from a dialog. A local file is
    /// locked before printing but emptied only once the PDF is made, so a locked file fails before anything is printed
    /// and a refused print keeps the old content; a file this call created is removed again when the print fails.
    /// </remarks>
    public async Task<bool> SavePdfAsync(Func<Task<byte[]>> print, string suggestedFileName, string fileTypeName)
    {
        var file = await ActiveWindow().StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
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
            await SaveLocalPdfAsync(print, path);
        }
        else
        {
            var pdf = await print();
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(pdf);
        }

        return true;
    }

    private static async Task SaveLocalPdfAsync(Func<Task<byte[]>> print, string path)
    {
        var existed = File.Exists(path);
        await using var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        byte[] pdf;
        try
        {
            pdf = await print();
        }
        catch
        {
            await stream.DisposeAsync();
            if (!existed)
            {
                File.Delete(path);
            }

            throw;
        }

        stream.SetLength(0);
        await stream.WriteAsync(pdf);
    }

    /// <remarks>The file stays in the temporary folder, because the viewer may read it after this returns.</remarks>
    public async Task<bool> PreviewPdfAsync(byte[] pdf, string fileName)
    {
        var path = Path.Combine(new PdfPreviewFolders(Path.GetTempPath()).Create().FullName, fileName);
        await File.WriteAllBytesAsync(path, pdf);
        return await owner().Launcher.LaunchFileInfoAsync(new FileInfo(path));
    }

    private Window ActiveWindow()
    {
        var main = owner();
        return main.OwnedWindows.LastOrDefault(window => window.IsVisible) ?? main;
    }
}
