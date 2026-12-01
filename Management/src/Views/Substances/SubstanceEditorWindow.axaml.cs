using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Substances;

namespace SciFiLarpNetwork.Management.Views.Substances;

public partial class SubstanceEditorWindow : Window
{
    public SubstanceEditorWindow()
    {
        InitializeComponent();
    }

    public SubstanceEditorWindow(SubstanceEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
