using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.CardPrints;

namespace SciFiLarpNetwork.Management.Views.CardPrints;

public partial class CardPrintWindow : Window
{
    public CardPrintWindow()
    {
        InitializeComponent();
    }

    public CardPrintWindow(CardPrintViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
