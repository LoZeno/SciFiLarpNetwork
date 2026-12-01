using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Substances;

namespace SciFiLarpNetwork.Management.Views.Substances;

public partial class SubstanceTypeCatalogWindow : Window
{
    public SubstanceTypeCatalogWindow()
    {
        InitializeComponent();
    }

    public SubstanceTypeCatalogWindow(SubstanceTypeCatalogViewModel catalog)
        : this()
    {
        DataContext = catalog;
        catalog.CloseRequested += (_, _) => Close();
    }
}
