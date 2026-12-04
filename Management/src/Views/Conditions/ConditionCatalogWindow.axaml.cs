using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Conditions;

namespace SciFiLarpNetwork.Management.Views.Conditions;

public partial class ConditionCatalogWindow : Window
{
    public ConditionCatalogWindow()
    {
        InitializeComponent();
    }

    public ConditionCatalogWindow(ConditionCatalogViewModel catalog)
        : this()
    {
        DataContext = catalog;
        catalog.CloseRequested += (_, _) => Close();
    }
}
