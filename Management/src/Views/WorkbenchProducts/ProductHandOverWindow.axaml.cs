using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.WorkbenchProducts;

namespace SciFiLarpNetwork.Management.Views.WorkbenchProducts;

public partial class ProductHandOverWindow : Window
{
    public ProductHandOverWindow()
    {
        InitializeComponent();
        Opened += (_, _) => PickupCodeBox.Focus();
    }

    public ProductHandOverWindow(ProductHandOverViewModel handOver)
        : this()
    {
        DataContext = handOver;
        handOver.CloseRequested += (_, _) => Close();
    }
}
