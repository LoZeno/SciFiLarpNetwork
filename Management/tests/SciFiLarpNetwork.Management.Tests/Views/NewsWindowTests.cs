using SciFiLarpNetwork.Management.Api;
using System.Net;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.Application;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Views.ContentBodies;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.News;
using SciFiLarpNetwork.Management.Views;
using SciFiLarpNetwork.Management.Views.Media;
using SciFiLarpNetwork.Management.Views.News;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class NewsWindowTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly string[] ToolbarLabels = ["Bold", "Italic", "Heading", "Bulleted list", "Numbered list", "Insert picture or video"];

    [Fact]
    public Task MainWindowShowsTheNewsScreenWhenItsEntryIsSelected() => AvaloniaUi.Run(async () =>
    {
        var viewModel = CreateViewModel(new FakeNewsApi());
        var window = new MainWindow(viewModel);
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.GetVisualDescendants().OfType<NewsScreenView>().Single().IsEffectivelyVisible);
        window.Close();
    });

    [Fact]
    public Task SelectedStoryIsDrawnWithItsFormattedText() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeNewsApi();
        api.AddStory("Fleet arrives", FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(1), "**Tonight** at the dock.");
        var viewModel = CreateViewModel(api);
        var window = new MainWindow(viewModel);
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        viewModel.News!.SelectedStory = viewModel.News.Stories[0];
        Dispatcher.UIThread.RunJobs();

        var text = window.GetVisualDescendants().OfType<FormattedTextBlock>().Single();
        Assert.Equal(
            new { Text = (string?)"Tonight at the dock.", FirstIsBold = true },
            new { Text = text.Inlines?.Text, FirstIsBold = text.Inlines![0].FontWeight == Avalonia.Media.FontWeight.Bold });
        window.Close();
    });

    [Fact]
    public Task StoryStaysOpenInTheWindowAfterItsTextIsPutBack() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeNewsApi();
        api.AddStory("Fleet lost", FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(1), "Nobody is left.");
        api.Stories[0] = api.Stories[0] with { Hack = new FakeHack("Fleet arrives", "It docks tonight.", FakeNewsApi.OdoId, Now) };
        var viewModel = CreateViewModel(api);
        var window = new MainWindow(viewModel);
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        viewModel.News!.SelectedStory = viewModel.News.Stories[0];
        Dispatcher.UIThread.RunJobs();

        await viewModel.News.PutTextBackCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(
            ("Fleet arrives", "The text of “Fleet arrives” is back."),
            (viewModel.News.DetailTitle, viewModel.News.StatusMessage));
        window.Close();
    });

    [Fact]
    public Task StoryChangedMeanwhileStaysOpenInTheWindow() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeNewsApi();
        api.AddStory("Fleet lost", FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(1), "Nobody is left.");
        api.Stories[0] = api.Stories[0] with { Hack = new FakeHack("Fleet arrives", "It docks tonight.", FakeNewsApi.OdoId, Now) };
        var viewModel = CreateViewModel(api);
        var window = new MainWindow(viewModel);
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        viewModel.News!.SelectedStory = viewModel.News.Stories[0];
        Dispatcher.UIThread.RunJobs();
        api.Stories[0] = api.Stories[0] with { Title = "Fleet found", Hack = null };
        api.Failures["restore-news-story"] = new ManagementApiException("errors.concurrentChange", HttpStatusCode.Conflict);

        await viewModel.News.PutTextBackCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(
            ("Fleet found", "The story changed meanwhile. It is now shown as it is."),
            (viewModel.News.DetailTitle, viewModel.News.StatusMessage));
        window.Close();
    });

    [Theory]
    [InlineData(1080, 720)]
    [InlineData(720, 480)]
    public Task TextOfAHackedStoryHasRoomBesideALongEarlierText(double width, double height) => AvaloniaUi.Run(async () =>
    {
        var (window, screen) = await ShowLongHackedStoryAsync(width, height);

        var text = screen.GetVisualDescendants().OfType<ContentPreviewView>()
            .Single(preview => AutomationProperties.GetName(preview) == "Fleet lost");

        Assert.InRange(text.FindAncestorOfType<ScrollViewer>()!.Viewport.Height, 150, double.PositiveInfinity);
        window.Close();
    });

    [Theory]
    [InlineData(1080, 720)]
    [InlineData(720, 480)]
    public Task PutTheTextBackIsNotCutOffByALongHackedStory(double width, double height) => AvaloniaUi.Run(async () =>
    {
        var (window, screen) = await ShowLongHackedStoryAsync(width, height);

        var button = screen.GetVisualDescendants().OfType<Button>().Single(candidate => candidate.Content as string == "Put the text back");
        var bottom = button.TranslatePoint(new Point(0, button.Bounds.Height), screen)!.Value.Y;

        Assert.InRange(bottom, button.Bounds.Height, screen.Bounds.Height);
        window.Close();
    });

    [Theory]
    [InlineData(1080, 720)]
    [InlineData(720, 480)]
    public Task TextOfAPlantedAndHackedStoryHasRoom(double width, double height) => AvaloniaUi.Run(async () =>
    {
        var (window, screen) = await ShowLongHackedStoryAsync(width, height, isPlanted: true);

        var text = screen.GetVisualDescendants().OfType<ContentPreviewView>()
            .Single(preview => AutomationProperties.GetName(preview) == "Fleet lost");

        Assert.InRange(text.FindAncestorOfType<ScrollViewer>()!.Viewport.Height, 150, double.PositiveInfinity);
        window.Close();
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task EditorWindowShowsTheBylineOfAPlantedStoryOnly(bool isPlanted) => AvaloniaUi.Run(async () =>
    {
        var api = new FakeNewsApi();
        api.AddStory("Dock closed", FakeNewsApi.CoreId, FakeNewsApi.Now.AddHours(-1), FakeNewsApi.Now.AddHours(1));
        if (isPlanted)
        {
            api.Stories[0] = Planted(api.Stories[0]);
        }

        var dialogs = new FakeNewsDialogs();
        var screen = await NewsScreens.OpenAsync(api, dialogs);
        await NewsScreens.SelectAsync(screen, "Dock closed");
        await screen.EditStoryCommand.ExecuteAsync();
        var window = new NewsEditorWindow(dialogs.LastEditor!);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var byline = window.GetVisualDescendants().OfType<TextBox>().Any(box =>
            box.IsEffectivelyVisible && AutomationProperties.GetName(box) == "Byline");

        Assert.Equal(isPlanted, byline);
        window.Close();
    });

    [Fact]
    public Task EditorWindowShowsTheToolbarAndThePreview() => AvaloniaUi.Run(async () =>
    {
        var dialogs = new FakeNewsDialogs();
        var screen = await NewsScreens.OpenAsync(new FakeNewsApi(), dialogs);
        await screen.NewStoryCommand.ExecuteAsync();
        dialogs.LastEditor!.BodyEditor.Body = "# Fleet";
        var window = new NewsEditorWindow(dialogs.LastEditor);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var buttons = window.GetVisualDescendants().OfType<Button>().Select(button => button.Content as string).ToArray();
        var preview = window.GetVisualDescendants().OfType<ContentPreviewView>().Single();
        Assert.Equal(
            new { Toolbar = true, Previewed = (string?)"Fleet" },
            new
            {
                Toolbar = ToolbarLabels.All(buttons.Contains),
                Previewed = preview.GetVisualDescendants().OfType<FormattedTextBlock>().Single().Inlines?.Text
            });
        window.Close();
    });

    [Fact]
    public Task MediaLibraryWindowStatesTheSizeLimits() => AvaloniaUi.Run(async () =>
    {
        var dialogs = new FakeNewsDialogs();
        var screen = await NewsScreens.OpenAsync(new FakeNewsApi(), dialogs);
        await screen.OpenMediaLibraryCommand.ExecuteAsync();
        var window = new MediaLibraryWindow(dialogs.LastLibrary!);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var texts = window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToArray();
        Assert.Contains("Pictures: PNG, JPEG, WebP, GIF, up to 5 MB and 4096 × 4096 pixels. Videos: WebM, MP4, up to 100 MB.", texts);
        window.Close();
    });

    [Fact]
    public Task SelectedVideoShowsAPlaySymbolAndNote() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeNewsApi();
        api.AddMedia("Launch", isVideo: true);
        var dialogs = new FakeNewsDialogs();
        var screen = await NewsScreens.OpenAsync(api, dialogs);
        await screen.OpenMediaLibraryCommand.ExecuteAsync();
        var library = dialogs.LastLibrary!;
        library.SelectedItem = library.Items.Single();
        var window = new MediaLibraryWindow(library);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var visibleTexts = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text).ToArray();
        Assert.Equal(
            new { Symbol = true, Note = true },
            new
            {
                Symbol = visibleTexts.Contains("▶"),
                Note = visibleTexts.Contains("Videos are not played here. Players see them in the game.")
            });
        window.Close();
    });

    /// <summary>Shows a story with a long text, a long earlier text and several hackers in a window of the given size.</summary>
    private static async Task<(MainWindow Window, NewsScreenView Screen)> ShowLongHackedStoryAsync(double width, double height,
        bool isPlanted = false)
    {
        var longText = string.Join("\n\n", Enumerable.Repeat("The fleet docks tonight, and nobody may leave the ring.", 40));
        var api = new FakeNewsApi();
        api.AddStory("Fleet lost", FakeNewsApi.CoreId, Now.AddHours(-1), Now.AddHours(1), longText);
        api.Stories[0] = api.Stories[0] with
        {
            Hack = new FakeHack("Fleet arrives", longText, FakeNewsApi.OdoId, Now) { HackerCount = 6 }
        };
        if (isPlanted)
        {
            api.Stories[0] = Planted(api.Stories[0]);
        }

        var viewModel = CreateViewModel(api);
        var window = new MainWindow(viewModel) { Width = width, Height = height };
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        viewModel.News!.SelectedStory = viewModel.News.Stories[0];
        Dispatcher.UIThread.RunJobs();
        return (window, window.GetVisualDescendants().OfType<NewsScreenView>().Single());
    }

    private static FakeStory Planted(FakeStory story) => story with
    {
        Byline = "Port Authority",
        Planting = new FakePlanting(FakeNewsApi.OdoId, Now, 7, 5),
        Flag = new FakeFlag(FakeNewsApi.KiraId, Now)
    };

    private static MainWindowViewModel CreateViewModel(FakeNewsApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(),
            new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(), new FakeCardTemplateDialogs(),
            new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeConditionDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(), new ManagementSettings());
}
