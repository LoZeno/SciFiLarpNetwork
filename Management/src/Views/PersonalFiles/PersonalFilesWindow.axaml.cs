using Avalonia.Controls;
using SciFiLarpNetwork.Management.ViewModels.PersonalFiles;

namespace SciFiLarpNetwork.Management.Views.PersonalFiles;

public partial class PersonalFilesWindow : Window
{
    public PersonalFilesWindow()
    {
        InitializeComponent();
    }

    public PersonalFilesWindow(PersonalFilesViewModel personalFiles)
        : this()
    {
        DataContext = personalFiles;
        personalFiles.CloseRequested += (_, _) => Close();
    }
}
