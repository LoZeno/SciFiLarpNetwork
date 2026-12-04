using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Conditions;

namespace SciFiLarpNetwork.Management.Views.Conditions;

/// <summary>Shows the condition screen's dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowConditionDialogService(Func<Window> owner) : IConditionDialogService
{
    public Task ShowCatalogAsync(ConditionCatalogViewModel catalog) => new ConditionCatalogWindow(catalog).ShowDialog(owner());

    public Task ShowEditorAsync(ConditionEditorViewModel editor) => new ConditionEditorWindow(editor).ShowDialog(ActiveWindow());

    public Task ShowAssignAsync(ConditionAssignViewModel assign) => new ConditionAssignWindow(assign).ShowDialog(owner());

    /// <remarks>Confirmations may come from the catalog or assign dialog, so they are owned by the active window.</remarks>
    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(ActiveWindow());

    private Window ActiveWindow()
    {
        var main = owner();
        return main.OwnedWindows.LastOrDefault(window => window.IsVisible) ?? main;
    }
}
