using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.LarpEvents;

namespace SciFiLarpNetwork.Management.Views.LarpEvents;

public partial class AccessCardPrintWindow : Window
{
    public AccessCardPrintWindow()
    {
        InitializeComponent();
    }

    public AccessCardPrintWindow(AccessCardPrintViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
