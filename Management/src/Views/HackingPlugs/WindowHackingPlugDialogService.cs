using Avalonia.Controls;
using Avalonia.Input.Platform;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

namespace SciFiLarpNetwork.Management.Views.HackingPlugs;

/// <summary>Shows the hacking plugs dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowHackingPlugDialogService(Func<Window> owner) : IHackingPlugDialogService
{
    public Task ShowEditorAsync(HackingPlugEditorViewModel editor) => new HackingPlugEditorWindow(editor).ShowDialog(owner());

    public Task ShowCodeAsync(HackingPlugCodeViewModel code) => new HackingPlugCodeWindow(code).ShowDialog(owner());

    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(owner());

    public Task CopyAsync(string text) =>
        TopLevel.GetTopLevel(owner())?.Clipboard?.SetTextAsync(text)
        ?? throw new InvalidOperationException("The clipboard is not available.");
}
