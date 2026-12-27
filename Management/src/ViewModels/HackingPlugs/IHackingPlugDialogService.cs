using SciFiLarpNetwork.Management.ViewModels.CardPrints;

namespace SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

/// <summary>Shows the hacking plugs screen's dialogs. Each task completes when its dialog closes.</summary>
public interface IHackingPlugDialogService
{
    Task ShowEditorAsync(HackingPlugEditorViewModel editor);

    Task ShowCardPrintAsync(CardPrintViewModel editor);

    Task<bool> ConfirmAsync(ConfirmationRequest request);

    /// <summary>
    /// Asks where to save a PDF, then makes it with <paramref name="print"/> and saves it there. Nothing is printed
    /// when the user cancels.
    /// </summary>
    /// <returns><see langword="false"/> when the user cancels.</returns>
    Task<bool> SavePdfAsync(Func<Task<byte[]>> print, string suggestedFileName, string fileTypeName);

    /// <summary>Opens the PDF in the computer's default PDF viewer.</summary>
    /// <returns><see langword="false"/> when no viewer could open it.</returns>
    Task<bool> PreviewPdfAsync(byte[] pdf, string fileName);
}
