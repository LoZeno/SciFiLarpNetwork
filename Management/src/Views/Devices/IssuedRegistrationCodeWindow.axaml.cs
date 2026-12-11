using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Devices;

namespace SciFiLarpNetwork.Management.Views.Devices;

public partial class IssuedRegistrationCodeWindow : Window
{
    public IssuedRegistrationCodeWindow()
    {
        InitializeComponent();
    }

    public IssuedRegistrationCodeWindow(IssuedRegistrationCodeViewModel issued)
        : this()
    {
        DataContext = issued;
        issued.CloseRequested += (_, _) => Close();
    }
}
