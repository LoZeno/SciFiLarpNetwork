using System.Collections.ObjectModel;
using System.Globalization;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Themes;

namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>
/// The dialog that picks networks with coloured toggles, for a new registration code or for a registered device. It
/// shows the SPEC-41 hint about which networks each kind of device should have. A failure keeps the dialog open with
/// the error, unless saving again cannot succeed.
/// </summary>
public sealed class DeviceNetworksEditorViewModel : CatalogEditorViewModel
{
    private readonly Func<DeviceNetworksEditorViewModel, Task<DeviceEditorOutcome>> _submit;
    private string? _defaultNetworkName;

    internal DeviceNetworksEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        DeviceNetworksEditorKind kind,
        string? deviceName,
        DeviceNetworkChoices choices,
        IEnumerable<Guid> selectedNetworkIds,
        Func<DeviceNetworksEditorViewModel, Task<DeviceEditorOutcome>> submit)
        : base(localizer, locale, kind == DeviceNetworksEditorKind.IssueCode ? "devices.issueCode" : "devices.editNetworks")
    {
        _submit = submit;
        Kind = kind;
        DeviceText = deviceName is null
            ? null
            : string.Format(CultureInfo.CurrentCulture, Translate("devices.deviceLabel"), deviceName);
        ShowChoices(choices, selectedNetworkIds);
    }

    public DeviceNetworksEditorKind Kind { get; }

    public ObservableCollection<DeviceNetworkToggle> Networks { get; } = [];

    public string NetworksLabel => Translate("devices.networks");

    /// <summary>"Issue code" for a new code, "Save" for a device.</summary>
    public string ConfirmLabel => Translate(Kind == DeviceNetworksEditorKind.IssueCode ? "devices.issue" : "common.save");

    public string? Intro => Kind == DeviceNetworksEditorKind.IssueCode ? Translate("devices.issueIntro") : null;

    public bool HasIntro => Intro is not null;

    public string? DeviceText { get; }

    public bool HasDeviceText => DeviceText is not null;

    public string Hint => _defaultNetworkName is null
        ? Translate("deviceRegistration.hintNoDefault")
        : Translate("deviceRegistration.hint").Replace("{0}", _defaultNetworkName, StringComparison.Ordinal);

    public string NoDefaultNetworkWarning => Translate("deviceRegistration.noDefaultNetwork");

    public bool HasNoDefaultNetwork => _defaultNetworkName is null;

    public string NoNetworksNote => Translate("deviceRegistration.noNetworks");

    public bool HasNoNetworks => Networks.Count == 0;

    /// <summary>The selected networks, in the order shown.</summary>
    public IReadOnlyList<Guid> SelectedNetworkIds =>
        [.. Networks.Where(network => network.IsSelected).Select(network => network.NetworkId)];

    /// <summary>The device version the save is checked against; updated when the dialog reloads after a conflict.</summary>
    internal long Version { get; set; }

    /// <summary>Replaces the networks offered, keeping the selection of those still offered.</summary>
    internal void ShowChoices(DeviceNetworkChoices choices, IEnumerable<Guid> selectedNetworkIds)
    {
        var selected = selectedNetworkIds.ToHashSet();
        Networks.Clear();
        foreach (var choice in choices.Networks)
        {
            Networks.Add(new DeviceNetworkToggle(choice.NetworkId, choice.Name, NetworkThemeLooks.For(choice.Theme),
                selected.Contains(choice.NetworkId)));
        }

        _defaultNetworkName = choices.DefaultNetworkName;
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(HasNoDefaultNetwork));
        OnPropertyChanged(nameof(HasNoNetworks));
    }

    private protected override async Task<bool> SubmitAsync()
    {
        var outcome = await _submit(this);
        if (outcome == DeviceEditorOutcome.Closed)
        {
            RequestClose();
        }

        return outcome == DeviceEditorOutcome.Saved;
    }
}
