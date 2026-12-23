using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.ViewModels.PersonalFiles;
using SciFiLarpNetwork.Management.ViewModels.PersonalFiles;
using SciFiLarpNetwork.Management.Views.PersonalFiles;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class PersonalFilesWindowTests
{
    [Fact]
    public Task WindowShowsTheTreeOfTheOnlyStorage() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        var window = await ShownAsync(api);

        var texts = window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToArray();

        Assert.Contains("Memo", texts);
        window.Close();
    });

    [Fact]
    public Task WindowOffersNoTextBoxToChangeAnything() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        var window = await ShownAsync(api);

        var textBoxes = window.GetVisualDescendants().OfType<TextBox>().Count(box => box.IsEffectivelyVisible);

        Assert.Equal(0, textBoxes);
        window.Close();
    });

    [Fact]
    public Task CloseClosesTheWindow() => AvaloniaUi.Run(async () =>
    {
        var window = await ShownAsync(new FakeStorageApi());

        ((PersonalFilesViewModel)window.DataContext!).CloseCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(window.IsVisible);
    });

    private static async Task<PersonalFilesWindow> ShownAsync(FakeStorageApi api)
    {
        var personalFiles = new PersonalFilesViewModel(api.Client, new JsonLocalizer(), "http://localhost/api", "en",
            FakeStorageApi.StoragesHref, "Kira");
        await personalFiles.LoadAsync();
        var window = new PersonalFilesWindow(personalFiles);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }
}
