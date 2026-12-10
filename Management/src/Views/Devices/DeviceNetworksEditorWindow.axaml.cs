using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Devices;

namespace SciFiLarpNetwork.Management.Views.Devices;

public partial class DeviceNetworksEditorWindow : Window
{
    public DeviceNetworksEditorWindow()
    {
        InitializeComponent();
    }

    public DeviceNetworksEditorWindow(DeviceNetworksEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
