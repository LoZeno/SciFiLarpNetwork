using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Devices;

namespace SciFiLarpNetwork.Management.Tests.TestDoubles;

/// <summary>Plays the user's part in each registered devices dialog through the supplied callbacks.</summary>
internal sealed class FakeDeviceDialogs : IDeviceDialogService
{
    public Func<DeviceNetworksEditorViewModel, Task> OnEditor { get; set; } = _ => Task.CompletedTask;

    public bool ConfirmResult { get; set; } = true;

    public DeviceNetworksEditorViewModel? LastEditor { get; private set; }

    public IssuedRegistrationCodeViewModel? LastIssuedCode { get; private set; }

    public List<ConfirmationRequest> Confirmations { get; } = [];

    public List<string> Copied { get; } = [];

    public Task ShowNetworksEditorAsync(DeviceNetworksEditorViewModel editor)
    {
        LastEditor = editor;
        return OnEditor(editor);
    }

    public Task ShowIssuedCodeAsync(IssuedRegistrationCodeViewModel issued)
    {
        LastIssuedCode = issued;
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(ConfirmationRequest request)
    {
        Confirmations.Add(request);
        return Task.FromResult(ConfirmResult);
    }

    public Task CopyAsync(string text)
    {
        Copied.Add(text);
        return Task.CompletedTask;
    }
}
