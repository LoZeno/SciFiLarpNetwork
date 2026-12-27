using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

namespace SciFiLarpNetwork.Management.Views.HackingPlugs;

public partial class HackingPlugEditorWindow : Window
{
    public HackingPlugEditorWindow()
    {
        InitializeComponent();
    }

    public HackingPlugEditorWindow(HackingPlugEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
