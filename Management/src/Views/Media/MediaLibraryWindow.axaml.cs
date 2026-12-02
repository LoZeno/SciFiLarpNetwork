using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.Media;

namespace SciFiLarpNetwork.Management.Views.Media;

public partial class MediaLibraryWindow : Window
{
    public MediaLibraryWindow()
    {
        InitializeComponent();
    }

    public MediaLibraryWindow(MediaLibraryViewModel library)
        : this()
    {
        DataContext = library;
        library.CloseRequested += (_, _) => Close();
    }
}
