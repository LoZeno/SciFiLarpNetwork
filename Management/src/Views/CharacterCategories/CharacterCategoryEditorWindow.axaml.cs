using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

namespace SciFiLarpNetwork.Management.Views.CharacterCategories;

public partial class CharacterCategoryEditorWindow : Window
{
    public CharacterCategoryEditorWindow()
    {
        InitializeComponent();
    }

    public CharacterCategoryEditorWindow(CharacterCategoryEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
