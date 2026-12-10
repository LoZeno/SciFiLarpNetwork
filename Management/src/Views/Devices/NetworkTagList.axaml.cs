using Avalonia.Controls;

namespace SciFiLarpNetwork.Management.Views.Devices;

/// <summary>A row of network names, each filled with its theme colour; a disabled network is dimmed.</summary>
public partial class NetworkTagList : ItemsControl
{
    public NetworkTagList()
    {
        InitializeComponent();
    }

    protected override Type StyleKeyOverride => typeof(ItemsControl);
}
