using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Conditions;

namespace SciFiLarpNetwork.Management.Views.Conditions;

public partial class ConditionEditorWindow : Window
{
    public ConditionEditorWindow()
    {
        InitializeComponent();
    }

    public ConditionEditorWindow(ConditionEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
