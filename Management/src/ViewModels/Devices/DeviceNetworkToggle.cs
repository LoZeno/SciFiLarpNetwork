using Avalonia.Media;
using SciFiLarpNetwork.Management.Themes;

namespace SciFiLarpNetwork.Management.ViewModels.Devices;

/// <summary>
/// One network button in the networks dialog: its theme colour with white text, or, when selected, the theme's light
/// colour with dark text, since several light colours are too bright for white text.
/// </summary>
public sealed class DeviceNetworkToggle(Guid networkId, string name, NetworkThemeLook look, bool isSelected) : ObservableViewModel
{
    private static readonly Color SelectedText = Color.Parse("#0B0F14");
    private bool _isSelected = isSelected;

    public Guid NetworkId { get; } = networkId;

    public string Name { get; } = name;

    public NetworkThemeLook Look { get; } = look;

    public Color Fill => IsSelected ? Look.Light : Look.Base;

    public Color TextColor => IsSelected ? SelectedText : Colors.White;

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
            OnPropertyChanged(nameof(Fill));
            OnPropertyChanged(nameof(TextColor));
        }
    }
}
