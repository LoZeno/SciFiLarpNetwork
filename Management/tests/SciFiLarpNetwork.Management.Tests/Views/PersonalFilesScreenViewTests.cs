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
    public Task SelectedFileShowsItsEncryptionHistory() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core").AddFile("Sealed", encryptionLevel: 2).Encryptions.Add(
            new FakeStorageEncryption(7, "Vex", 2, DateTimeOffset.UnixEpoch));
        var (window, personalFiles) = await ShownWithViewModelAsync(api);
        personalFiles.SelectedNode = personalFiles.TreeRoots.Single();
        await SettleAsync(personalFiles);

        var texts = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible)
            .Select(block => block.Text);

        Assert.Contains(texts, text => text?.StartsWith("Level 2 by #7 Vex", StringComparison.Ordinal) == true);
        window.Close();
    });

    [Fact]
    public Task OnlyTextBoxOfAReaderIsTheSearch() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeStorageApi { IsAdministrator = false };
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

    [Theory]
    [InlineData(FakeStorageApi.KiraHref)]
    [InlineData(FakeStorageApi.StoragesHref)]
    public Task ReloadIsShownAfterAFailedLoad(string failedHref) => AvaloniaUi.Run(async () =>
    {
        var api = new FakeStorageApi();
        api.AddStorage("Core");
        api.GetFailures[failedHref] = new HttpRequestException("offline");
        var window = await ShownAsync(api);

        var reload = window.GetVisualDescendants().OfType<Button>().Where(button => Equals(button.Content, "Reload"));

        Assert.True(reload.Single().IsEffectivelyVisible);
        window.Close();
    });

    /// <summary>Reload reads the open file again, so its text is fresh; nothing else reads it again.</summary>
    [Theory]
    [InlineData("reload", 1)]
    [InlineData("order", 0)]
    [InlineData("language", 0)]
    [InlineData("search", 0)]
    [InlineData("archived", 0)]
    public Task OpenFileStaysOpenWhenTheListsAreFilledAgain(string change, int freshReads) => AvaloniaUi.Run(async () =>
    {
        var api = new FakeStorageApi();
        var storage = api.AddStorage("Core");
        storage.AddFile("Bravo");
        var memo = storage.AddFile("Alpha");
        var (window, personalFiles) = await ShownWithViewModelAsync(api);
        var tree = window.GetVisualDescendants().OfType<TreeView>().Single();
        tree.SelectedItem = personalFiles.TreeRoots.Single(node => node.Id == memo.Id);
        await SettleAsync(personalFiles);
        var fileReads = FileReads(api, storage, memo);

        await ChangeAsync(personalFiles, change);
        await SettleAsync(personalFiles);

        Assert.Equal((memo.Id, true, fileReads + freshReads),
            ((tree.SelectedItem as Management.ViewModels.ContentTrees.ContentTreeNode)?.Id, personalFiles.HasNodePreview,
                FileReads(api, storage, memo)));
        window.Close();
    });

    private static int FileReads(FakeStorageApi api, FakeStorage storage, FakeStorageFile file) =>
        api.Gets.Count(href => href == FakeStorageApi.FileHref(storage, file));

    private static async Task ChangeAsync(PersonalFilesScreenViewModel personalFiles, string change)
    {
        switch (change)
        {
            case "reload":
                await personalFiles.ReloadCommand.ExecuteAsync();
                break;
            case "order":
                personalFiles.SelectedSort = personalFiles.SortChoices[1];
                break;
            case "language":
                personalFiles.Locale = "it";
                break;
            case "search":
                await personalFiles.FindCharactersCommand.ExecuteAsync();
                break;
            case "archived":
                personalFiles.ShowArchivedCharacters = true;
                break;
        }
    }

    private static async Task SettleAsync(PersonalFilesScreenViewModel personalFiles)
    {
        Dispatcher.UIThread.RunJobs();
        for (var attempt = 0; personalFiles.IsBusy && attempt < 100; attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }

        Dispatcher.UIThread.RunJobs();
    }

    private static async Task<Window> ShownAsync(FakeStorageApi api) => (await ShownWithViewModelAsync(api)).Window;

    private static async Task<(Window Window, PersonalFilesScreenViewModel PersonalFiles)> ShownWithViewModelAsync(FakeStorageApi api)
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
        return (window, personalFiles);
    }
}
