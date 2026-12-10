namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>Shows the registered devices screen's dialogs. Each task completes when its dialog closes.</summary>
public interface IDeviceDialogService
{
    Task ShowNetworksEditorAsync(DeviceNetworksEditorViewModel editor);

    Task ShowIssuedCodeAsync(IssuedRegistrationCodeViewModel issued);

    Task<bool> ConfirmAsync(ConfirmationRequest request);

    /// <summary>Puts <paramref name="text"/> on the clipboard.</summary>
    Task CopyAsync(string text);
}
