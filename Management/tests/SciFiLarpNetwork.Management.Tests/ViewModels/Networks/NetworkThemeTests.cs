using Avalonia.Media;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Networks;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Networks;

public sealed class NetworkThemeTests
{
    private const string BackgroundsPath = "avares://SciFiLarpNetwork.Management/Themes/backgrounds/";

    [Fact]
    public async Task ThemesHaveTheSpec46Colours()
    {
        var editor = await OpenNewNetworkDialogAsync();

        Assert.Equal(
            [
                ("blue", Color.Parse("#003F59"), Color.Parse("#5EADE6")),
                ("red", Color.Parse("#761C1C"), Color.Parse("#E55F5E")),
                ("green", Color.Parse("#1E8734"), Color.Parse("#26F425")),
                ("yellow", Color.Parse("#77761C"), Color.Parse("#E7E763")),
                ("amber", Color.Parse("#8A5A12"), Color.Parse("#F2A93B")),
                ("grey", Color.Parse("#4A5058"), Color.Parse("#C8CDD2")),
                ("purple", Color.Parse("#5A2A78"), Color.Parse("#B47BE8"))
            ],
            editor.Themes.Select(theme => (theme.Name, theme.Look.Base, theme.Look.Light)));
    }

    [Fact]
    public async Task NewNetworkDialogShowsTheFirstThemeBackground()
    {
        var editor = await OpenNewNetworkDialogAsync();

        Assert.Equal($"{BackgroundsPath}blue.svg", editor.ThemeBackground);
    }

    [Fact]
    public async Task ChoosingAnotherThemeShowsItsBackground()
    {
        var editor = await OpenNewNetworkDialogAsync();

        editor.SelectedTheme = editor.Themes.Single(theme => theme.Name == "yellow");

        Assert.Equal($"{BackgroundsPath}yellow.svg", editor.ThemeBackground);
    }

    [Fact]
    public async Task ChoosingAnotherThemeNotifiesTheBackgroundChange()
    {
        var editor = await OpenNewNetworkDialogAsync();
        var changed = new List<string?>();
        editor.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        editor.SelectedTheme = editor.Themes.Single(theme => theme.Name == "red");

        Assert.Contains(nameof(NetworkEditorViewModel.ThemeBackground), changed);
    }

    [Fact]
    public void AThemeThisClientDoesNotKnowLooksLikeBlue()
    {
        var choice = new NetworkThemeChoice("teal", "Teal");

        Assert.Equal("blue", choice.Look.Name);
    }

    private static async Task<NetworkEditorViewModel> OpenNewNetworkDialogAsync()
    {
        var dialogs = new FakeNetworkDialogs();
        var catalog = new NetworkCatalogViewModel(
            new FakeNetworkApi(), new JsonLocalizer(), dialogs, "http://localhost:5000/api", "en", FakeNetworkApi.NetworksHref);
        await catalog.LoadAsync();
        await catalog.NewNetworkCommand.ExecuteAsync();
        return dialogs.LastEditor!;
    }
}
