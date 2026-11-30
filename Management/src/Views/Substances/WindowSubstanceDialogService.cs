using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Substances;
using SciFiLarpNetwork.Management.Views.Items;

namespace SciFiLarpNetwork.Management.Views.Substances;

/// <summary>
/// Shows the substance screen's dialogs as modal windows over the window returned by <paramref name="owner"/>. Picking a
/// picture and opening a PDF work as on the item screen.
/// </summary>
public sealed class WindowSubstanceDialogService(Func<Window> owner) : ISubstanceDialogService
{
    private readonly WindowItemDialogService _files = new(owner);

    public Task ShowSubstanceEditorAsync(SubstanceEditorViewModel editor) => new SubstanceEditorWindow(editor).ShowDialog(owner());

    /// <remarks>A new substance's recipe is changed from the substance dialog, so this is owned by the active window.</remarks>
    public Task ShowIngredientEditorAsync(SubstanceIngredientEditorViewModel editor) =>
        new SubstanceIngredientEditorWindow(editor).ShowDialog(ActiveWindow());

    public Task ShowTypeCatalogAsync(SubstanceTypeCatalogViewModel catalog) =>
        new SubstanceTypeCatalogWindow(catalog).ShowDialog(owner());

    public Task ShowTypeEditorAsync(SubstanceTypeEditorViewModel editor) =>
        new SubstanceTypeEditorWindow(editor).ShowDialog(ActiveWindow());

    /// <remarks>Confirmations may come from the type catalog dialog, so they are owned by the active window.</remarks>
    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(ActiveWindow());

    public Task<byte[]?> PickImageAsync() => _files.PickImageAsync();

    public Task<bool> OpenPdfAsync(byte[] pdf, string fileName) => _files.OpenPdfAsync(pdf, fileName);

    private Window ActiveWindow()
    {
        var main = owner();
        return main.OwnedWindows.LastOrDefault(window => window.IsVisible) ?? main;
    }
}
