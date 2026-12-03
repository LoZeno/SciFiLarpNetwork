using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Datapads;

namespace SciFiLarpNetwork.Management.Views.Datapads;

public partial class DatapadFolderEditorWindow : Window
{
    public DatapadFolderEditorWindow()
    {
        InitializeComponent();
    }

    public DatapadFolderEditorWindow(DatapadFolderEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
