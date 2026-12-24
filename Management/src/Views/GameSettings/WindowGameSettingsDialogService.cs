using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.GameSettings;

namespace SciFiLarpNetwork.Management.Views.GameSettings;

/// <summary>Shows the game settings dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowGameSettingsDialogService(Func<Window> owner) : IGameSettingsDialogService
{
    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(owner());
}
