using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Substances;

namespace SciFiLarpNetwork.Management.Views.Substances;

public partial class SubstanceIngredientEditorWindow : Window
{
    public SubstanceIngredientEditorWindow()
    {
        InitializeComponent();
    }

    public SubstanceIngredientEditorWindow(SubstanceIngredientEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
