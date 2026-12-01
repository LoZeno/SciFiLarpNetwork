namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <summary>Shows the substance screen's dialogs. Each task completes when its dialog closes.</summary>
public interface ISubstanceDialogService
{
    Task ShowSubstanceEditorAsync(SubstanceEditorViewModel editor);

    Task ShowIngredientEditorAsync(SubstanceIngredientEditorViewModel editor);

    Task ShowTypeCatalogAsync(SubstanceTypeCatalogViewModel catalog);

    /// <remarks>Opened from the type catalog dialog, so it is owned by that dialog.</remarks>
    Task ShowTypeEditorAsync(SubstanceTypeEditorViewModel editor);

    Task<bool> ConfirmAsync(ConfirmationRequest request);

    /// <summary>
    /// Lets the user choose a PNG, JPEG, or WebP file and returns its bytes, or <see langword="null"/> when the user
    /// cancels.
    /// </summary>
    Task<byte[]?> PickImageAsync();

    /// <summary>Opens the PDF in the computer's default PDF viewer.</summary>
    /// <returns><see langword="false"/> when no viewer could open it.</returns>
    Task<bool> OpenPdfAsync(byte[] pdf, string fileName);
}
