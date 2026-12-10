using SciFiLarpNetwork.Management.Themes;

namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>One network button in the networks dialog, filled with its theme colour.</summary>
public sealed class DeviceNetworkToggle(Guid networkId, string name, NetworkThemeLook look, bool isSelected) : ObservableViewModel
{
    private bool _isSelected = isSelected;

    public Guid NetworkId { get; } = networkId;

    public string Name { get; } = name;

    public NetworkThemeLook Look { get; } = look;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            OnPropertyChanged();
        }
    }
}
