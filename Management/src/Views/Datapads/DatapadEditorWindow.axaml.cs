using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Datapads;

namespace SciFiLarpNetwork.Management.Views.Datapads;

public partial class DatapadEditorWindow : Window
{
    public DatapadEditorWindow()
    {
        InitializeComponent();
    }

    public DatapadEditorWindow(DatapadEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
