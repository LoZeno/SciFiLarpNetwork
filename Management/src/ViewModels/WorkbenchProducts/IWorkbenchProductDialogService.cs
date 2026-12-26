namespace SciFiLarpNetwork.Management.ViewModels.WorkbenchProducts;

/// <summary>Shows the workbench product screen's dialogs. Each task completes when its dialog closes.</summary>
public interface IWorkbenchProductDialogService
{
    Task ShowHandOverAsync(ProductHandOverViewModel handOver);

    Task<bool> ConfirmAsync(ConfirmationRequest request);

    /// <summary>Opens the PDF in the computer's default PDF viewer.</summary>
    /// <returns><see langword="false"/> when no viewer could open it.</returns>
    Task<bool> OpenPdfAsync(byte[] pdf, string fileName);
}
