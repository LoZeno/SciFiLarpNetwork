using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.EventPrints;

namespace SciFiLarpNetwork.Management.Views.EventPrints;

public partial class EventPrintEntryEditorWindow : Window
{
    public EventPrintEntryEditorWindow()
    {
        InitializeComponent();
    }

    public EventPrintEntryEditorWindow(EventPrintEntryEditorViewModel editor)
        : this()
    {
        DataContext = editor;
        editor.CloseRequested += (_, _) => Close();
    }
}
