using Avalonia.Controls;
using Avalonia.Input.Platform;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Devices;

namespace SciFiLarpNetwork.Management.Views.Devices;

/// <summary>Shows the registered devices dialogs as modal windows over the window returned by <paramref name="owner"/>.</summary>
public sealed class WindowDeviceDialogService(Func<Window> owner) : IDeviceDialogService
{
    public Task ShowNetworksEditorAsync(DeviceNetworksEditorViewModel editor) =>
        new DeviceNetworksEditorWindow(editor).ShowDialog(owner());

    public Task ShowIssuedCodeAsync(IssuedRegistrationCodeViewModel issued) =>
        new IssuedRegistrationCodeWindow(issued).ShowDialog(owner());

    public Task<bool> ConfirmAsync(ConfirmationRequest request) =>
        new ConfirmationWindow(request).ShowDialog<bool>(owner());

    public Task CopyAsync(string text) =>
        TopLevel.GetTopLevel(owner())?.Clipboard?.SetTextAsync(text)
        ?? throw new InvalidOperationException("The clipboard is not available.");
}
