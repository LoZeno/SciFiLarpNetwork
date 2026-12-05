using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

namespace SciFiLarpNetwork.Management.Views.AdministratorAccounts;

/// <summary>Shows the administrator account dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowAdministratorAccountDialogService(Func<Window> owner) : IAdministratorAccountDialogService
{
    public Task ShowEditorAsync(AdministratorAccountEditorViewModel editor) =>
        new AdministratorAccountEditorWindow(editor).ShowDialog(owner());

    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(owner());
}
