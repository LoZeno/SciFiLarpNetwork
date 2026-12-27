using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

namespace SciFiLarpNetwork.Management.Views.HackingPlugs;

public partial class HackingPlugCodeWindow : Window
{
    public HackingPlugCodeWindow()
    {
        InitializeComponent();
    }

    public HackingPlugCodeWindow(HackingPlugCodeViewModel code)
        : this()
    {
        DataContext = code;
        code.CloseRequested += (_, _) => Close();
    }
}
