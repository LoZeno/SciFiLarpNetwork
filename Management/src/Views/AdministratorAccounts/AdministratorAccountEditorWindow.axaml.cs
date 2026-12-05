using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

namespace SciFiLarpNetwork.Management.Views.AdministratorAccounts;

public partial class AdministratorAccountEditorWindow : Window
{
    public AdministratorAccountEditorWindow()
    {
        InitializeComponent();
    }

    public AdministratorAccountEditorWindow(AdministratorAccountEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
