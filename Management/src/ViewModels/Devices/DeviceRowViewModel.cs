using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;

namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>One registered device on the devices screen, with the commands the API offers for it.</summary>
public sealed class DeviceRowViewModel
{
    internal const string ChangeNetworksAction = "change-device-networks";
    internal const string UnregisterAction = "unregister-device";

    internal DeviceRowViewModel(
        DeviceScreenViewModel screen,
        SirenSubEntity entity,
        string name,
        IReadOnlyList<DeviceNetworkTag> networks,
        IReadOnlyList<Guid> networkIds,
        string registeredAt,
        string registeredBy,
        long version)
    {
        Entity = entity;
        Name = name;
        Networks = networks;
        NetworkIds = networkIds;
        RegisteredAt = registeredAt;
        RegisteredBy = registeredBy;
        Version = version;
        EditNetworksCommand = new AsyncCommand(() => screen.EditNetworksAsync(this), screen.ReportUnexpectedFailure,
            () => screen.CanRun(entity.FindAction(ChangeNetworksAction)));
        UnregisterCommand = new AsyncCommand(() => screen.UnregisterAsync(this), screen.ReportUnexpectedFailure,
            () => screen.CanRun(entity.FindAction(UnregisterAction)));
    }

    public string Name { get; }

    public IReadOnlyList<DeviceNetworkTag> Networks { get; }

    public string RegisteredAt { get; }

    public string RegisteredBy { get; }

    /// <summary>Whether the API offers any change for this device; readers get none.</summary>
    public bool CanChange => Entity.Actions is { Count: > 0 };

    public AsyncCommand EditNetworksCommand { get; }

    public AsyncCommand UnregisterCommand { get; }

    internal SirenSubEntity Entity { get; }

    internal IReadOnlyList<Guid> NetworkIds { get; }

    internal long Version { get; }

    internal void NotifyCommandsChanged()
    {
        EditNetworksCommand.NotifyCanExecuteChanged();
        UnregisterCommand.NotifyCanExecuteChanged();
    }
}
