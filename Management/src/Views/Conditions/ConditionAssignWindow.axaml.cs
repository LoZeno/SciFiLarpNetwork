using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Conditions;

namespace SciFiLarpNetwork.Management.Views.Conditions;

public partial class ConditionAssignWindow : Window
{
    public ConditionAssignWindow()
    {
        InitializeComponent();
    }

    public ConditionAssignWindow(ConditionAssignViewModel assign)
        : this()
    {
        DataContext = assign;
        assign.CloseRequested += (_, _) => Close();
    }
}
