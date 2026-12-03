using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Datapads;

namespace SciFiLarpNetwork.Management.Views.Datapads;

public partial class DatapadFileEditorWindow : Window
{
    public DatapadFileEditorWindow()
    {
        InitializeComponent();
    }

    public DatapadFileEditorWindow(DatapadFileEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
