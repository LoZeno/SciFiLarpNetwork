using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.ViewModels.PersonalFiles;
using SciFiLarpNetwork.Management.ViewModels.PersonalFiles;
using SciFiLarpNetwork.Management.Views.PersonalFiles;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class PersonalFilesScreenViewTests
{
    [Fact]
    public Task ScreenShowsTheTreeOfTheFoundCharactersOnlyStorage() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        var window = await ShownAsync(api);

        var texts = window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToArray();

        Assert.Contains("Memo", texts);
        window.Close();
    });

    [Fact]
    public Task OnlyTextBoxIsTheSearch() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Memo");
        var window = await ShownAsync(api);

        var textBoxes = window.GetVisualDescendants().OfType<TextBox>().Where(box => box.IsEffectivelyVisible)
            .Select(box => box.PlaceholderText);

        Assert.Equal(["Search by name, number or Storage label"], textBoxes);
        window.Close();
    });

    [Fact]
    public Task OnlyStorageChoiceIsShownSwitchedOff() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        var window = await ShownAsync(api);

        var storage = window.GetVisualDescendants().OfType<ComboBox>()
            .Single(box => Avalonia.Automation.AutomationProperties.GetName(box) == "Storage");

        Assert.Equal((true, false), (storage.IsEffectivelyVisible, storage.IsEnabled));
        window.Close();
    });

    private static async Task<Window> ShownAsync(FakeStorageApi api)
    {
        var personalFiles = new PersonalFilesScreenViewModel(api.Client, new JsonLocalizer(), "http://localhost/api", "en",
            FakeStorageApi.CharactersHref);
        await personalFiles.LoadAsync();
        personalFiles.SearchText = "Kira";
        await personalFiles.FindCharactersCommand.ExecuteAsync();
        for (var attempt = 0; personalFiles.IsBusy && attempt < 100; attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        var window = new Window { Width = 1100, Height = 760, Content = new PersonalFilesScreenView { DataContext = personalFiles } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }
}
