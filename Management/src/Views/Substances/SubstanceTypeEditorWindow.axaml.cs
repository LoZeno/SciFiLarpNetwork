using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Substances;

namespace SciFiLarpNetwork.Management.Views.Substances;

public partial class SubstanceTypeEditorWindow : Window
{
    public SubstanceTypeEditorWindow()
    {
        InitializeComponent();
    }

    public SubstanceTypeEditorWindow(SubstanceTypeEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
