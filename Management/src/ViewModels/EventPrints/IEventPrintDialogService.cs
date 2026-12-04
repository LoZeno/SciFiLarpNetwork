namespace SciFiLarpNetwork.Management.ViewModels.EventPrints;

/// <summary>Shows the event printing screen's dialogs. Each task completes when its dialog closes.</summary>
public interface IEventPrintDialogService
{
    Task ShowEntryEditorAsync(EventPrintEntryEditorViewModel editor);

    Task<bool> ConfirmAsync(ConfirmationRequest request);

    /// <summary>Asks for the folder a print saves its files in.</summary>
    /// <returns><see langword="null"/> when the user cancels.</returns>
    Task<IEventPrintFolder?> PickFolderAsync(string title);

    /// <summary>Opens the PDF in the computer's default PDF viewer.</summary>
    /// <returns><see langword="false"/> when no viewer could open it.</returns>
    Task<bool> PreviewPdfAsync(byte[] pdf, string fileName);
}
